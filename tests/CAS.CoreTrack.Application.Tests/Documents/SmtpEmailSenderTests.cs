using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Infrastructure.Documents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>
/// The guard paths of the SMTP sender, none of which reaches the network: D9 (not configured = skip)
/// and header safety (rejected before any connection is opened). The host below is never contacted.
/// </summary>
public sealed class SmtpEmailSenderTests
{
	private sealed class CapturingLogger : ILogger<SmtpEmailSender>
	{
		public List<(LogLevel Level, string Text)> Entries { get; } = [];
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => true;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
	}

	private static (SmtpEmailSender Sender, CapturingLogger Log) Make(string from = "coretrack@corp.test", string host = "smtp.invalid")
	{
		var log = new CapturingLogger();
		var options = Options.Create(new EmailOptions { From = from, Smtp = new SmtpOptions { Host = host } });
		return (new SmtpEmailSender(options, log), log);
	}

	private static EmailMessage Message(string subject = "Scorecard", string to = "ana@corp.test", string? cc = null) =>
		new([to], subject, "<p>Hi</p>", cc is null ? null : [cc],
			[new EmailAttachment("a.pdf", "application/pdf", [1, 2, 3])]);

	[Theory]
	[InlineData("", "smtp.invalid")]
	[InlineData("  ", "smtp.invalid")]
	[InlineData("coretrack@corp.test", "")]
	public async Task D9_unconfigured_sender_warns_and_skips_without_throwing(string from, string host)
	{
		var (sender, log) = Make(from, host);

		await sender.SendAsync(Message());

		Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning);
	}

	[Fact]
	public async Task D9_skip_never_logs_the_body_or_attachment()
	{
		var (sender, log) = Make(from: "");

		await sender.SendAsync(Message());

		Assert.DoesNotContain(log.Entries, e => e.Text.Contains("<p>Hi</p>") || e.Text.Contains("a.pdf"));
	}

	[Theory]
	[InlineData("Scorecard\r\nBcc: boss@evil.test")]
	[InlineData("Scorecard\nBcc: boss@evil.test")]
	[InlineData("Scorecard\rX")]
	public async Task Header_safety_a_line_break_in_the_subject_is_rejected(string subject)
	{
		var (sender, _) = Make();

		await Assert.ThrowsAsync<ArgumentException>(() => sender.SendAsync(Message(subject)));
	}

	[Theory]
	[InlineData("not-an-address")]
	[InlineData("a@x.test,b@y.test")]
	[InlineData("a@x.test; b@y.test")]
	[InlineData("")]
	[InlineData("ana@corp.test\r\nBcc: boss@evil.test")]
	[InlineData("\"Ana\r\nBcc: x@y.test\" <ana@corp.test>")]
	public async Task Header_safety_an_invalid_recipient_throws_and_nothing_is_sent(string to)
	{
		var (sender, _) = Make();

		await Assert.ThrowsAsync<ArgumentException>(() => sender.SendAsync(Message(to: to)));
	}

	[Fact]
	public async Task An_invalid_cc_throws_rather_than_dropping_it()
	{
		var (sender, _) = Make();

		await Assert.ThrowsAsync<ArgumentException>(() => sender.SendAsync(Message(cc: "nope")));
	}

	[Fact]
	public async Task A_message_with_no_recipient_throws()
	{
		var (sender, _) = Make();

		await Assert.ThrowsAsync<ArgumentException>(() =>
			sender.SendAsync(new EmailMessage([], "Scorecard", "<p>Hi</p>")));
	}

	[Fact]
	public async Task An_invalid_from_address_throws()
	{
		var (sender, _) = Make(from: "not-an-address");

		await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(Message()));
	}

	[Fact]
	public void BuildMessage_carries_recipients_subject_html_and_attachment()
	{
		var (sender, _) = Make();

		var mime = sender.BuildMessage(Message(cc: "tl@corp.test"));

		Assert.Equal("coretrack@corp.test", mime.From.Mailboxes.Single().Address);
		Assert.Equal("ana@corp.test", mime.To.Mailboxes.Single().Address);
		Assert.Equal("tl@corp.test", mime.Cc.Mailboxes.Single().Address);
		Assert.Equal("Scorecard", mime.Subject);
		Assert.Equal("<p>Hi</p>", mime.HtmlBody);
		Assert.Single(mime.Attachments);
	}

	[Fact]
	public async Task Credentials_without_tls_to_a_remote_host_are_refused_before_connecting()
	{
		var options = Options.Create(new EmailOptions
		{
			From = "coretrack@corp.test",
			Smtp = new SmtpOptions { Host = "smtp.invalid", Port = 25, UseStartTls = false, Username = "u", Password = "p" },
		});
		var sender = new SmtpEmailSender(options, new CapturingLogger());

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(Message()));
		Assert.Contains("clear text", ex.Message);
	}

	// ---- SEC L3: no plaintext to a remote server unless Email:Smtp:AllowPlaintext is true ----

	private static SmtpOptions Plain(string host, bool? allowPlaintext = null, string? username = null) =>
		new() { Host = host, Port = 25, UseStartTls = false, AllowPlaintext = allowPlaintext, Username = username, Password = "p" };

	[Fact]
	public async Task SEC_L3_no_tls_to_a_remote_host_is_refused_before_connecting()
	{
		var sender = new SmtpEmailSender(
			Options.Create(new EmailOptions { From = "coretrack@corp.test", Smtp = Plain("smtp.invalid") }), new CapturingLogger());

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(Message()));
		Assert.Contains("Email:Smtp:AllowPlaintext", ex.Message);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(false)]
	public void SEC_L3_plaintext_to_a_remote_host_needs_allow_plaintext_true(bool? allow) =>
		Assert.Throws<InvalidOperationException>(() => SmtpEmailSender.ConnectionSecurity(Plain("mail.corp.test", allow)));

	[Fact]
	public void SEC_L3_plaintext_is_allowed_when_explicitly_configured_or_to_this_machine()
	{
		Assert.Equal(MailKit.Security.SecureSocketOptions.None, SmtpEmailSender.ConnectionSecurity(Plain("mail.corp.test", allowPlaintext: true)));
		Assert.Equal(MailKit.Security.SecureSocketOptions.None, SmtpEmailSender.ConnectionSecurity(Plain("localhost")));
		Assert.Equal(MailKit.Security.SecureSocketOptions.None, SmtpEmailSender.ConnectionSecurity(Plain("127.0.0.1")));
	}

	[Fact]
	public void SEC_L3_tls_settings_are_unchanged()
	{
		Assert.Equal(MailKit.Security.SecureSocketOptions.StartTls, SmtpEmailSender.ConnectionSecurity(new SmtpOptions { Host = "mail.corp.test" }));
		Assert.Equal(MailKit.Security.SecureSocketOptions.SslOnConnect,
			SmtpEmailSender.ConnectionSecurity(new SmtpOptions { Host = "mail.corp.test", Port = 465, UseStartTls = false }));
	}

	[Fact]
	public void SEC_L3_allow_plaintext_never_allows_credentials_in_clear_text()
	{
		var ex = Assert.Throws<InvalidOperationException>(() =>
			SmtpEmailSender.ConnectionSecurity(Plain("mail.corp.test", allowPlaintext: true, username: "u")));
		Assert.Contains("clear text", ex.Message);
	}

	[Fact]
	public void SEC_L3_the_committed_appsettings_carry_an_empty_allow_plaintext()
	{
		var configuration = new ConfigurationBuilder()
			.AddJsonFile(FindUp("src/CAS.CoreTrack.Web.Server/appsettings.json"), optional: false).Build();

		Assert.Equal("", configuration["Email:Smtp:AllowPlaintext"]);
		Assert.Null(configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>()!.Smtp.AllowPlaintext);
	}

	[Fact]
	public async Task D9_the_committed_appsettings_bind_and_skip_the_send()
	{
		// The real committed file: Port and UseStartTls ship as "" and must not break binding.
		var path = FindUp("src/CAS.CoreTrack.Web.Server/appsettings.json");
		var configuration = new ConfigurationBuilder().AddJsonFile(path, optional: false).Build();
		var services = new ServiceCollection();
		services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
		using var provider = services.BuildServiceProvider();
		var log = new CapturingLogger();
		var sender = new SmtpEmailSender(provider.GetRequiredService<IOptions<EmailOptions>>(), log);

		await sender.SendAsync(Message());

		Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning);
	}

	private static string FindUp(string relative)
	{
		for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
		{
			var candidate = Path.Combine(dir.FullName, relative);
			if (File.Exists(candidate)) return candidate;
		}
		throw new FileNotFoundException($"{relative} not found above {AppContext.BaseDirectory}.");
	}
}
