using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Bank.Api.Middlewares;

public class ExceptionMiddleware : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (UnauthorizedAccessException ex)
        {
            await WriteProblem(context, 401, "Unauthorized", ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            await WriteProblem(context, 409, "Concurrency conflict",
                "Another request updated the same data. Please retry.");
        }
        catch (DbUpdateException ex)
        {
            await WriteProblem(context, 400, "Database error", ex.InnerException?.Message ?? ex.Message);
        }
        catch (Exception ex)
        {
            await WriteProblem(context, 500, "Server error", ex.Message);
        }
    }

    private static async Task WriteProblem(HttpContext context, int status, string title, string detail)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";  //esi chista ?

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        var json = JsonSerializer.Serialize(problem);
        await context.Response.WriteAsync(json);
    }
}
