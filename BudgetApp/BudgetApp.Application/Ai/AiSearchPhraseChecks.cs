using System.Globalization;
using System.Text.RegularExpressions;
using BudgetApp.Application.Transactions;

namespace BudgetApp.Application.Ai;

// Deliberately narrow independent checks, not a general natural-language parser.
// Quoted literals are left to the model's description interpretation, not treated
// as date/amount instructions. Full numeric tokens are consumed before validation.
internal sealed record AiSearchPhraseChecks(string Text, decimal? Min, bool MinExclusive, decimal? Max, bool MaxExclusive)
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(50);
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    public static AiSearchPhraseChecks Create(string query)
    {
        var text = MaskQuotedText(query);
        decimal? min = null, max = null;
        var minExclusive = false;
        var maxExclusive = false;
        var matches = Regex.Matches(text,
            @"\b(?<operator>over|more than|at least|under|less than|at most)\s+(?<amount>[-+]?\$?\s*[-+]?[0-9][0-9.,\p{L}_]*)",
            Options, MatchTimeout);
        if (matches.Count > 0 && Has(text, @"\b(?:or|either)\b"))
            throw new ArgumentException("Use one amount range, without 'or', or use the regular filters.");
        if (matches.Count > 0 && Has(text, @"\b(?:not|never|except|excluding|exclude|without|don't|do not)\s+(?:(?:amounts?|transactions?|purchases?)\s+)?(?:over|more than|at least|under|less than|at most)\b"))
            throw new ArgumentException("Use a direct amount range, such as over 50 and at most 100, or use the regular filters.");
        foreach (Match match in matches)
        {
            if (Has(text[(match.Index + match.Length)..], @"\A\s+[0-9]")) throw AmountFormatError();
            var amount = ParseAmountToken(match.Groups["amount"].Value);
            var phrase = match.Groups["operator"].Value.ToLowerInvariant();
            var lower = phrase is "over" or "more than" or "at least";
            var strict = phrase is "over" or "more than" or "under" or "less than";
            if (lower)
            {
                if (min is null || amount > min) { min = amount; minExclusive = strict; }
                else if (amount == min) minExclusive |= strict;
            }
            else
            {
                if (max is null || amount < max) { max = amount; maxExclusive = strict; }
                else if (amount == max) maxExclusive |= strict;
            }
        }
        TransactionSearchCriteria.ValidateAmounts(min, max, minExclusive, maxExclusive);
        return new(text, min, minExclusive, max, maxExclusive);
    }

    public void Validate(AiSearchPlan plan)
    {
        if (plan.Unsupported || plan.ClarificationNeeded) return;
        if (Has(Text, @"\blast month\b") && plan.DateMode != "LastMonth" ||
            Has(Text, @"\bthis month\b") && plan.DateMode != "ThisMonth")
            throw new AiRequestException(AiFailure.InvalidResponse);
        try
        {
            if (Min.HasValue && (SavedTransactionFilterDefinition.ParseAmount(plan.MinAmount) != Min || plan.MinAmountExclusive != MinExclusive) ||
                Max.HasValue && (SavedTransactionFilterDefinition.ParseAmount(plan.MaxAmount) != Max || plan.MaxAmountExclusive != MaxExclusive))
                throw new AiRequestException(AiFailure.InvalidResponse);
        }
        catch (ArgumentException) { throw new AiRequestException(AiFailure.InvalidResponse); }
    }

    private static bool Has(string text, string pattern) => Regex.IsMatch(text, pattern, Options, MatchTimeout);

    private static decimal ParseAmountToken(string token)
    {
        var value = string.Concat(token.Where(character => !char.IsWhiteSpace(character))).Replace("$", "");
        // Permit one sentence-ending separator; never read a prefix of 1,50,
        // 1.000,50, 12..5, 1e3 or 1k as a smaller valid number.
        if (value.EndsWith('.') || value.EndsWith(',')) value = value[..^1];
        if (!Regex.IsMatch(value, @"\A[+-]?(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)(?:\.[0-9]{1,4})?\z", Options, MatchTimeout) ||
            !decimal.TryParse(value.Replace(",", ""), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var amount))
            throw AmountFormatError();
        try { TransactionSearchCriteria.ValidateAmounts(amount, null, false, false); }
        catch (ArgumentException) { throw AmountFormatError(); }
        return amount;
    }

    private static ArgumentException AmountFormatError() =>
        new("Use amounts like 1000.50 or 1,000.50, with at most four decimal places. For example: over $1,000.");

    private static string MaskQuotedText(string query)
    {
        var text = query.ToCharArray();
        char? closing = null;
        for (var index = 0; index < query.Length; index++)
        {
            var character = query[index];
            if (closing.HasValue)
            {
                text[index] = ' ';
                if (character == '\\' && index + 1 < query.Length) text[++index] = ' ';
                else if (character == closing) closing = null;
            }
            else if (character is '"' or '\u201c' or '\u2018' || character == '\'' && (index == 0 || !char.IsLetterOrDigit(query[index - 1])))
            {
                closing = character switch { '\u201c' => '\u201d', '\u2018' => '\u2019', _ => character };
                text[index] = ' ';
            }
        }
        if (closing.HasValue) throw new ArgumentException("Close the quotation marks around your description, then preview again.");
        return new(text);
    }
}
