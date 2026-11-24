using Microsoft.AspNetCore.Mvc.Filters;

namespace CAS.CoreTrack.Web.Server.Filters;

/// <summary>
/// SEC L1: the response carries a record's personal data (names, attendance, scores, signatures), so no
/// browser or proxy may keep a copy: <c>Cache-Control: no-store</c>, plus <c>Pragma: no-cache</c> for
/// HTTP/1.0 caches. Put it on each record read and file download.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class NoStoreAttribute : ResultFilterAttribute
{
	public override void OnResultExecuting(ResultExecutingContext context)
	{
		var headers = context.HttpContext.Response.Headers;
		headers.CacheControl = "no-store";
		headers.Pragma = "no-cache";
	}
}
