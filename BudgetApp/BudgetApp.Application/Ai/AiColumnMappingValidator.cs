using System.Text;
using System.Text.RegularExpressions;

namespace BudgetApp.Application.Ai;

public static class AiColumnMappingValidator
{
    public const int MaxHeaders = 32;
    public const int MaxHeaderLength = 128;
    public const int MaxHeaderBytes = 1024;
    public static void ValidateHeaders(IReadOnlyList<string>? headers)
    {
        if (headers is null || headers.Count is < 1 or > MaxHeaders ||
            headers.Any(h => string.IsNullOrWhiteSpace(h) || h.Length > MaxHeaderLength || h.Any(char.IsControl)) ||
            headers.Sum(h => Encoding.UTF8.GetByteCount(h)) > MaxHeaderBytes ||
            headers.Select(h => h.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Count)
            throw new ArgumentException("Supply 1–32 distinct, nonblank headers, at most 128 characters each and 1,024 UTF-8 bytes in total, without control characters.");
    }

    public static AiMappingSuggestion Validate(IReadOnlyList<string> headers, AiColumnMapping mapping)
    {
        ValidateHeaders(headers);
        var assigned = new[] { mapping.DateColumn, mapping.DescriptionColumn, mapping.DebitColumn, mapping.CreditColumn, mapping.AmountColumn }
            .Where(value => value is not null).ToArray();
        if (assigned.Any(value => !headers.Contains(value!, StringComparer.Ordinal)) ||
            assigned.Distinct(StringComparer.OrdinalIgnoreCase).Count() != assigned.Length ||
            mapping.AmountColumn is not null && (mapping.DebitColumn is not null || mapping.CreditColumn is not null))
            throw new AiRequestException(AiFailure.InvalidResponse);
        if (new[] { mapping.AmountColumn, mapping.DebitColumn, mapping.CreditColumn }.Any(column => column is not null &&
            Regex.IsMatch(column, @"\bbalance\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50))))
            throw new AiRequestException(AiFailure.InvalidResponse);

        var warnings = new List<AiMappingWarning>();
        // A deliberately conservative English-header heuristic, not a claim of
        // universal ambiguity detection. Every suggestion still needs confirmation.
        var dateCandidates = headers.Count(header => Regex.IsMatch(header,
            @"\b(date|posted|booking)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)));
        if (dateCandidates > 1 && mapping.DateColumn is not null)
        {
            mapping = mapping with { DateColumn = null };
            warnings.Add(new("AmbiguousDate", "Multiple possible date columns were found. Choose the intended transaction date."));
        }
        if (mapping.DateColumn is null) warnings.Add(new("MissingDate", "Choose a transaction-date column."));
        if (mapping.DescriptionColumn is null) warnings.Add(new("MissingDescription", "Choose a description column."));
        if (mapping.AmountColumn is null && mapping.DebitColumn is null && mapping.CreditColumn is null)
            warnings.Add(new("MissingAmount", "Choose a combined amount column or separate debit/credit columns. Never use an account balance."));
        warnings.Add(new("ReviewRequired", "Check all mappings and preview parsed rows. Date format, amount signs and currency must be confirmed separately."));
        var complete = mapping.DateColumn is not null && mapping.DescriptionColumn is not null &&
            (mapping.AmountColumn is not null || mapping.DebitColumn is not null || mapping.CreditColumn is not null);
        return new(mapping, complete, warnings);
    }
}
