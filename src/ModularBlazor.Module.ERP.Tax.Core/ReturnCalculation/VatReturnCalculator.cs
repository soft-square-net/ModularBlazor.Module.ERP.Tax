using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;

namespace ModularBlazor.Module.ERP.Tax.Core.ReturnCalculation;

/// <summary>Why a tax line cannot be placed in the return, or null when it can.</summary>
public static class NotClassifiedRules
{
    /// <summary><c>no-code</c>: the line has no tax code. <c>unknown-code</c>: the code is not known here, or is a withholding code. <c>no-box</c>: the company has a layout and no active box of the side holds the code.</summary>
    public static string? Reason(string side, string? taxCode, IReadOnlyDictionary<string, string> knownKinds, IReadOnlyCollection<ReturnBox> activeBoxes)
    {
        if (taxCode is null) return "no-code";
        if (!knownKinds.TryGetValue(taxCode, out var kind) || kind == "withholding") return "unknown-code";
        return activeBoxes.Count > 0 && !activeBoxes.Any(b => b.Side == side && b.Has(taxCode)) ? "no-box" : null;
    }
}

/// <summary>What one box of the layout holds in a period: its net and tax, taking credit and debit notes off, and how many documents and lines it came from.</summary>
public sealed record BoxFigure(ReturnBox Box, decimal Net, decimal Tax, int Documents, int Lines);

/// <summary>
/// The figures of one period: each box, the output tax (sales boxes), the input tax (purchases boxes), the amount carried in from the previous period, what is payable
/// or carried forward, and how many tax lines the layout could not place.
/// </summary>
public sealed record PeriodFigures(
    int Year, int Number, DateOnly Start, DateOnly End, IReadOnlyList<BoxFigure> Boxes, decimal Output, decimal Input, decimal CarriedIn, decimal Payable, decimal CarriedOut,
    int Documents, int NotClassified)
{
    /// <summary>Output tax less input tax, before anything carried in.</summary>
    public decimal Result => Output - Input;
}

/// <summary>
/// The VAT return worked out from the document copies and a company's layout. Pure: it reads what it is given and keeps nothing. A sales box adds output tax and a purchases box
/// input tax; a credit note or debit note takes back. When input tax exceeds output tax (after what was carried in) nothing is payable and the excess is carried forward to the next period.
/// </summary>
public static class VatReturnCalculator
{
    /// <summary>Every period from the one of the company's first document up to (<paramref name="year"/>, <paramref name="number"/>), each carrying forward into the next. A period before any document is one period with nothing carried in.</summary>
    public static IReadOnlyList<PeriodFigures> Chain(
        string frequency, int year, int number, IReadOnlyCollection<TaxDocument> documents, IReadOnlyCollection<ReturnBox> boxes, IReadOnlyDictionary<string, string> knownKinds,
        IReadOnlyDictionary<(int Year, int Number), decimal>? frozenCarriedOut = null)
    {
        var (_, targetEnd) = Periods.Range(frequency, year, number);
        var vat = documents.Where(d => d.Side is not null && d.Date <= targetEnd).ToList();
        var active = boxes.Where(b => b.IsActive).OrderBy(b => b.Side == ReturnBox.Sales ? 0 : 1).ThenBy(b => b.SortOrder).ThenBy(b => b.Code).ToList();

        var first = vat.Count == 0 ? (year, number) : (vat.Min(d => d.Date).Year, Periods.Of(frequency, vat.Min(d => d.Date)));
        var chain = new List<PeriodFigures>();
        var carried = 0m;
        for (var (y, n) = first; (y, n).CompareTo((year, number)) <= 0 && chain.Count < Periods.MaxChain; (y, n) = n == Periods.Count(frequency) ? (y + 1, 1) : (y, n + 1))
        {
            var period = Figures(frequency, y, n, vat, active, knownKinds, carried);
            chain.Add(period);
            // A filed period passes on what it was filed with, whatever the documents say now.
            carried = frozenCarriedOut is not null && frozenCarriedOut.TryGetValue((y, n), out var frozen) ? frozen : period.CarriedOut;
        }
        return chain;
    }

    public static PeriodFigures Figures(
        string frequency, int year, int number, IReadOnlyCollection<TaxDocument> documents, IReadOnlyCollection<ReturnBox> activeBoxes, IReadOnlyDictionary<string, string> knownKinds, decimal carriedIn)
    {
        var (start, end) = Periods.Range(frequency, year, number);
        var inPeriod = documents.Where(d => d.Side is not null && d.Date >= start && d.Date <= end).ToList();

        var figures = new List<BoxFigure>();
        foreach (var box in activeBoxes)
        {
            decimal net = 0, tax = 0;
            var docs = new HashSet<TaxDocument>(ReferenceEqualityComparer.Instance);
            var lines = 0;
            foreach (var doc in inPeriod.Where(d => d.Side == box.Side))
                foreach (var line in doc.Lines.Where(l => l.TaxCode is not null && box.Has(l.TaxCode)))
                {
                    var sign = doc.TakesBack ? -1m : 1m;
                    net += sign * line.Net;
                    tax += sign * line.Tax;
                    lines++;
                    docs.Add(doc);
                }
            figures.Add(new BoxFigure(box, net, tax, docs.Count, lines));
        }

        var output = figures.Where(f => f.Box.Side == ReturnBox.Sales).Sum(f => f.Tax);
        var input = figures.Where(f => f.Box.Side == ReturnBox.Purchases).Sum(f => f.Tax);
        var balance = output - input - carriedIn;
        var notClassified = inPeriod.Sum(d => d.Lines.Count(l => NotClassifiedRules.Reason(d.Side!, l.TaxCode, knownKinds, activeBoxes) is not null));
        return new PeriodFigures(year, number, start, end, figures, output, input, carriedIn, Math.Max(0m, balance), Math.Max(0m, -balance), inPeriod.Count, notClassified);
    }
}
