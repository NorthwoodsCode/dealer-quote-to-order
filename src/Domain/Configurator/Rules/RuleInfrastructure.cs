using System.Globalization;

namespace DealerQuoteToOrder.Domain.Configurator;

/// <summary>A rule the model evaluates against one resolved selection.</summary>
internal interface IRule
{
    public RuleDefinition Definition { get; }

    public void Evaluate(Selection selection, EvaluationState state);
}

/// <summary>Resolved option values: every option has a value, defaults filling the gaps.</summary>
internal sealed class Selection(IReadOnlyDictionary<string, string> values)
{
    public string this[string optionId] => values[optionId];

    /// <summary>Gets the numeric value of an option; <c>none</c> counts as zero.</summary>
    public decimal Number(string optionId) =>
        values[optionId] == "none" ? 0m : decimal.Parse(values[optionId], CultureInfo.InvariantCulture);

    /// <summary>Gets how many sidelites are selected: none 0, left or right 1, both 2.</summary>
    public int SideliteCount => values["sidelites"] switch
    {
        "none" => 0,
        "both" => 2,
        _ => 1,
    };
}

/// <summary>What the rules produce while one configuration is evaluated.</summary>
internal sealed class EvaluationState
{
    public List<Violation> Violations { get; } = [];

    public Dictionary<string, string> Derived { get; } = [];

    public List<PriceAdder> Adders { get; } = [];

    public int AdderLeadTimeDays { get; set; }
}

/// <summary>One check of a rule: when <see cref="IsViolated"/> holds the message is reported.</summary>
internal sealed record RuleClause(Func<Selection, bool> IsViolated, string Message, params string[] OptionIds);

/// <summary>Shared evaluation of rules made of violation clauses.</summary>
internal abstract class ClauseRule(string id, RuleKind kind, string description, IReadOnlyList<RuleClause> clauses) : IRule
{
    public RuleDefinition Definition { get; } = new(id, kind, description);

    public void Evaluate(Selection selection, EvaluationState state)
    {
        foreach (RuleClause clause in clauses.Where(clause => clause.IsViolated(selection)))
        {
            state.Violations.Add(new Violation(Definition.Id, clause.Message, clause.OptionIds));
        }
    }
}

/// <summary>Forbids a combination of selections.</summary>
internal sealed class ExcludesRule(string id, string description, RuleClause clause)
    : ClauseRule(id, RuleKind.Excludes, description, [clause]);

/// <summary>Demands a companion selection.</summary>
internal sealed class RequiresRule(string id, string description, params RuleClause[] clauses)
    : ClauseRule(id, RuleKind.Requires, description, clauses);

/// <summary>Computes values from the selections into the derived map.</summary>
internal sealed class DerivedRule(string id, string description, Action<Selection, IDictionary<string, string>> compute) : IRule
{
    public RuleDefinition Definition { get; } = new(id, RuleKind.Derived, description);

    public void Evaluate(Selection selection, EvaluationState state) => compute(selection, state.Derived);
}

/// <summary>What an adder charges for one selection.</summary>
internal sealed record AdderOutcome(string Label, decimal Amount, int LeadTimeDays = 0);

/// <summary>Adds a price and lead time when a selection departs from the included default.</summary>
internal sealed class AdderRule(string id, string description, Func<Selection, AdderOutcome?> price) : IRule
{
    public RuleDefinition Definition { get; } = new(id, RuleKind.Adder, description);

    public void Evaluate(Selection selection, EvaluationState state)
    {
        AdderOutcome? outcome = price(selection);
        if (outcome is null)
        {
            return;
        }

        state.AdderLeadTimeDays += outcome.LeadTimeDays;
        if (outcome.Amount != 0m)
        {
            state.Adders.Add(new PriceAdder(Definition.Id, outcome.Label, outcome.Amount));
        }
    }
}
