// src/api/Lynxi.Api/Common/Pipeline.cs
// What every /api request passes through: one database transaction (which is what carries the practice and role to
// row-level security, ADR 0006), request validation, and the translation of a refused rule into HTTP 422 with a code (ADR 0007).
using FluentValidation;
using Lynxi.Domain;
using Lynxi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lynxi.Api.Common;

/// <summary>Thrown by a handler when a domain rule refuses the request. The client receives the code and words the message itself.</summary>
public sealed class RuleException(RuleViolation code) : Exception(code.ToString())
{
    public RuleViolation Code { get; } = code;

    public static void ThrowIf(RuleViolation? violation)
    {
        if (violation is { } code) throw new RuleException(code);
    }
}

/// <summary>Work to do only once the transaction has committed: live updates to the dashboard and push notifications.</summary>
public sealed class AfterCommit(ILogger<AfterCommit> logger)
{
    private readonly List<Func<CancellationToken, Task>> _actions = [];

    public void Do(Func<CancellationToken, Task> action) => _actions.Add(action);

    public async Task RunAsync(CancellationToken ct)
    {
        foreach (var action in _actions)
        {
            try { await action(ct); }
            catch (Exception e) { logger.LogWarning(e, "A notification could not be sent after the change was saved."); }
        }
        _actions.Clear();
    }
}

/// <summary>Opens the request's transaction before the handler and commits it before the response is written, so a client never sees success for a change that was not saved.</summary>
public sealed class TransactionFilter(LynxiDbContext db, AfterCommit afterCommit) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var ct = context.HttpContext.RequestAborted;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await next(context);
            await transaction.CommitAsync(ct);
            await afterCommit.RunAsync(ct);
            return result;
        }
        catch (RuleException e)
        {
            await transaction.RollbackAsync(ct);
            return Problems.Rule(e.Code);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await transaction.RollbackAsync(ct);
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Already exists");
        }
    }
}

public static class Problems
{
    /// <summary>HTTP 422 with the rule's code in the "code" field.</summary>
    public static IResult Rule(RuleViolation code) => Results.Problem(
        statusCode: StatusCodes.Status422UnprocessableEntity,
        title: "The request was refused by a rule.",
        extensions: new Dictionary<string, object?> { ["code"] = code.ToString() });
}

/// <summary>Runs the FluentValidation validator for the request body and answers 400 with the errors when it fails.</summary>
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var body = context.Arguments.OfType<T>().FirstOrDefault();
        if (body is null) return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "A request body is required.");
        var result = await validator.ValidateAsync(body, context.HttpContext.RequestAborted);
        return result.IsValid ? await next(context) : Results.ValidationProblem(result.ToDictionary());
    }
}

public static class PipelineExtensions
{
    public static RouteHandlerBuilder Validate<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationFilter<T>>().ProducesValidationProblem();

    /// <summary>Documents the 422 answer in the OpenAPI document.</summary>
    public static RouteHandlerBuilder CanRefuse(this RouteHandlerBuilder builder) =>
        builder.ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
