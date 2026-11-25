using System.Reflection;
using CAS.CoreTrack.Web.Server.Controllers;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace CAS.CoreTrack.Application.Tests.Scorecard;

/// <summary>SEC L1: the scorecard record reads and the PDF are never kept by a browser or proxy cache.</summary>
public sealed class ScorecardNoStoreTests
{
	[Theory]
	[InlineData(nameof(ScorecardsController.GetById))]
	[InlineData(nameof(ScorecardsController.GetMine))]
	[InlineData(nameof(ScorecardsController.GetTable))]
	[InlineData(nameof(ScorecardsController.GetDashboardSummary))]
	[InlineData(nameof(ScorecardsController.DownloadPdf))]
	[InlineData(nameof(ScorecardsController.GetSummaryReport))] // attendance and SFR3 data about a person
	public void SEC_L1_record_reads_and_the_pdf_are_no_store(string action) =>
		Assert.NotNull(typeof(ScorecardsController).GetMethod(action)!.GetCustomAttribute<NoStoreAttribute>());

	[Theory]
	[InlineData(nameof(ScorecardsController.Create))]
	[InlineData(nameof(ScorecardsController.Update))]
	public void BR_SCR_007_create_and_update_carry_the_request_size_limit(string action) =>
		Assert.Equal(16_000_000, ((IRequestSizeLimitMetadata)typeof(ScorecardsController).GetMethod(action)!
			.GetCustomAttribute<RequestSizeLimitAttribute>()!).MaxRequestBodySize);

	[Fact]
	public void SEC_L1_no_store_sets_cache_control_and_pragma()
	{
		var http = new DefaultHttpContext();
		var context = new ResultExecutingContext(
			new ActionContext(http, new RouteData(), new ActionDescriptor()), [], new OkResult(), controller: new object());

		new NoStoreAttribute().OnResultExecuting(context);

		Assert.Equal("no-store", http.Response.Headers.CacheControl.ToString());
		Assert.Equal("no-cache", http.Response.Headers.Pragma.ToString());
	}
}
