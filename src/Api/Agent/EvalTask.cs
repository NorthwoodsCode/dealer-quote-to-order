using System.Text.Json;

namespace DealerQuoteToOrder.Api.Agent;

/// <summary>One recorded tool call of an eval task.</summary>
/// <param name="Tool">The tool's snake-case name.</param>
/// <param name="Arguments">The arguments object the call carries.</param>
/// <param name="Expect">What the call must end in: <c>ok</c>, <c>rejected</c> or <c>denied</c>.</param>
public sealed record EvalStep(string Tool, JsonElement? Arguments, string Expect);

/// <summary>One line the final cart must hold.</summary>
/// <param name="ProductId">The SKU.</param>
/// <param name="Uom">Unit code.</param>
/// <param name="Qty">Quantity.</param>
/// <param name="UnitPrice">The customer's contract unit price at that quantity.</param>
public sealed record ExpectedLine(string ProductId, string Uom, int Qty, decimal UnitPrice);

/// <summary>The cart a task must end with.</summary>
/// <param name="Lines">The lines, in any order.</param>
public sealed record ExpectedCart(IReadOnlyList<ExpectedLine> Lines);

/// <summary>An eval task: a natural-language ask, the recorded tool calls that answer it and the cart they must leave.</summary>
/// <param name="Id">The task id; equals the file name.</param>
/// <param name="Title">Short title.</param>
/// <param name="Prompt">The natural-language ask a person would give a model.</param>
/// <param name="CustomerId">The customer the task runs for.</param>
/// <param name="Transcript">The recorded calls, in order.</param>
/// <param name="ExpectedCart">The cart after the last call.</param>
public sealed record EvalTask(string Id, string Title, string Prompt, string CustomerId, IReadOnlyList<EvalStep> Transcript, ExpectedCart ExpectedCart);
