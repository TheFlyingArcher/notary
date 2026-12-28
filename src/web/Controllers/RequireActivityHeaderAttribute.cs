using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Notary.Web.Controllers;

/// <summary>
/// Cross-site request protection for the activity endpoint: answers 400 unless the request carries the header. Another
/// site cannot send a custom header without a CORS preflight, which this application never allows. This says nothing
/// about who the caller is; the action still authenticates them.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireActivityHeaderAttribute : Attribute, IResourceFilter
{
    public const string HeaderName = "X-Notary-Activity";

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (context.HttpContext.Request.Headers[HeaderName] != "1")
        {
            context.Result = new BadRequestResult();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
