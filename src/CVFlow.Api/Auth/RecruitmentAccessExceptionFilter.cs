using CVFlow.Application.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CVFlow.Api.Auth;

public sealed class RecruitmentAccessExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is RecruitmentInputException input)
        {
            context.Result = new JsonResult(new { error = input.Message }) { StatusCode = 400 };
            context.ExceptionHandled = true;
            return;
        }
        if (context.Exception is not RecruitmentAccessException access) return;

        var (status, error) = access.Failure switch
        {
            RecruitmentAccessFailure.Unauthenticated => (401, "Authentication required."),
            RecruitmentAccessFailure.UnsupportedRole => (403, "Access forbidden."),
            _ => (404, "Resource not found.")
        };
        context.Result = new JsonResult(new { error }) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
