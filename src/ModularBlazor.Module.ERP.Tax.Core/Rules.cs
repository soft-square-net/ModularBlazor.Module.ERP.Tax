namespace ModularBlazor.Module.ERP.Tax.Core;

/// <summary>The checks the aggregates share.</summary>
public static class Rules
{
    public const int NameMaxLength = 200;
    public const int CompanyCodeMaxLength = 20;
    public const int CodeMaxLength = 20;

    /// <summary>The codes MasterData and HR send (a party code, a tax code), at most 30.</summary>
    public const int PartyCodeMaxLength = 30;

    /// <summary>A code as MasterData sends it: trimmed and in capitals, so the same code from two events is the same code. Never refused (the owner owns the rule).</summary>
    public static string PartyCode(string? code) => (code ?? "").Trim().ToUpperInvariant();

    /// <summary>A short code people type: English letters, digits and hyphens, upper case.</summary>
    public static string Code(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= maxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or hyphens.");
    }

    /// <summary>Optional text: trimmed, null when empty, refused when longer than <paramref name="max"/>.</summary>
    public static string? Text(string? text, int max, string what)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length <= max ? value : throw new DomainException($"A {what} is at most {max} characters.");
    }

    /// <summary>The English and Arabic names; one of them may be left out and takes the other.</summary>
    public static (string En, string Ar) Names(string? nameEn, string? nameAr)
    {
        var en = nameEn?.Trim() ?? "";
        var ar = nameAr?.Trim() ?? "";
        if (en.Length == 0) en = ar;
        if (ar.Length == 0) ar = en;
        if (en.Length == 0) throw new DomainException("A name is needed, in English or Arabic.");
        if (en.Length > NameMaxLength || ar.Length > NameMaxLength)
            throw new DomainException($"A name is at most {NameMaxLength} characters.");
        return (en, ar);
    }

    /// <summary>The kind of a MasterData tax code, as it is kept here: "vat", "exempt" or "withholding".</summary>
    public static string Kind(string? kind) => (kind ?? "").Trim().ToLowerInvariant() switch
    {
        "vat" => "vat",
        "exempt" => "exempt",
        "withholding" => "withholding",
        _ => throw new DomainException("A tax code is vat, exempt or withholding.")
    };

    /// <summary>How often a return is filed: "monthly" or "quarterly".</summary>
    public static string Frequency(string? frequency) => (frequency ?? "").Trim().ToLowerInvariant() switch
    {
        "monthly" => "monthly",
        "quarterly" => "quarterly",
        _ => throw new DomainException("A return is filed monthly or quarterly.")
    };

    /// <summary>The day of the following month a return is due: 1 to 31 (31 means the end of the month).</summary>
    public static int DueDay(int day) => day is >= 1 and <= 31 ? day : throw new DomainException("The due day is a day of the month, 1 to 31 (31 means the end of the month).");

    /// <summary>The kinds of posted document the module keeps: invoice and credit note (sales), bill and debit note (purchases), receipt and payment (withholding), expense claim and petty cash spend (input VAT, purchases side).</summary>
    public static string DocumentKind(string? kind) => (kind ?? "").Trim().ToLowerInvariant() switch
    {
        "invoice" => "invoice",
        "credit-note" => "credit-note",
        "bill" => "bill",
        "debit-note" => "debit-note",
        "receipt" => "receipt",
        "payment" => "payment",
        "expense-claim" => "expense-claim",
        "petty-cash" => "petty-cash",
        _ => throw new DomainException("A document is an invoice, credit note, bill, debit note, receipt, payment, expense claim or petty cash spend.")
    };

    /// <summary>The role of a ledger account in the tax return: output or input VAT, withholding we owe, withholding we hold as a credit.</summary>
    public static string AccountRole(string? role) => (role ?? "").Trim().ToLowerInvariant() switch
    {
        "output-vat" => "output-vat",
        "input-vat" => "input-vat",
        "withholding-payable" => "withholding-payable",
        "withholding-receivable" => "withholding-receivable",
        _ => throw new DomainException("A tax account is output-vat, input-vat, withholding-payable or withholding-receivable.")
    };

    /// <summary>The side of a return a box is on: "sales" (output tax) or "purchases" (input tax).</summary>
    public static string Side(string? side) => (side ?? "").Trim().ToLowerInvariant() switch
    {
        "sales" => "sales",
        "purchases" => "purchases",
        _ => throw new DomainException("A box is on the sales side or the purchases side.")
    };
}
