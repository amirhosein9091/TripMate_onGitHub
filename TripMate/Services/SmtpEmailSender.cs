using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;
using System.Text;

namespace TripMate.Services
{
    public sealed class SmtpEmailOptions
    {
        public string Host { get; set; } = "smtp.gmail.com";
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string From { get; set; } = string.Empty;
        public string FromName { get; set; } = "TripMate";
        public int TimeoutSeconds { get; set; } = 20;
    }

    public sealed class SmtpEmailSender : IEmailSender
    {
        private readonly SmtpEmailOptions _options;

        private readonly IHostEnvironment _environment;
        private readonly ILogger<SmtpEmailSender> _logger;

        public SmtpEmailSender(
            IOptions<SmtpEmailOptions> options,
            IHostEnvironment environment,
            ILogger<SmtpEmailSender> logger)
        {
            _options = options.Value;
            _environment = environment;
            _logger = logger;
        }

        public async Task SendEmailAsync(
            string email,
            string subject,
            string htmlMessage)
        {
            if (string.IsNullOrWhiteSpace(_options.Host) ||
                _options.Port is < 1 or > 65535)
            {
                throw new InvalidOperationException(
                    "SMTP host or port is invalid. Check Email:Smtp:Host and Email:Smtp:Port.");
            }

            if (string.IsNullOrWhiteSpace(_options.Username) ||
                string.IsNullOrWhiteSpace(_options.Password))
            {
                // Local testing without a mail account: save the message to a file.
                if (_environment.IsDevelopment())
                {
                    await SaveToFileAsync(email, subject, htmlMessage);
                    return;
                }

                throw new InvalidOperationException(
                    "SMTP authentication is not configured. Set Email:Smtp:Username and Email:Smtp:Password to your Gmail address and Google App Password.");
            }

            if (_options.Host.Equals("smtp.gmail.com", StringComparison.OrdinalIgnoreCase) &&
                (_options.Port != 587 || !_options.EnableSsl))
            {
                throw new InvalidOperationException(
                    "Gmail SMTP requires smtp.gmail.com on port 587 with TLS enabled.");
            }

            var fromAddress = string.IsNullOrWhiteSpace(_options.From)
                ? _options.Username.Trim()
                : _options.From.Trim();

            var appPassword = string.Concat(
                _options.Password.Where(character => !char.IsWhiteSpace(character)));

            using var message = new MailMessage
            {
                From = new MailAddress(
                    fromAddress,
                    _options.FromName,
                    Encoding.UTF8),
                Subject = subject,
                SubjectEncoding = Encoding.UTF8,
                Body = htmlMessage,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };

            message.To.Add(new MailAddress(email));

            using var client = new SmtpClient(_options.Host.Trim(), _options.Port)
            {
                DeliveryMethod = SmtpDeliveryMethod.Network,
                EnableSsl = _options.EnableSsl,
                UseDefaultCredentials = false,
                Timeout = Math.Clamp(_options.TimeoutSeconds, 5, 120) * 1000,
                Credentials = new NetworkCredential(
                    _options.Username.Trim(),
                    appPassword)
            };

            await client.SendMailAsync(message);
        }

        private async Task SaveToFileAsync(
            string email,
            string subject,
            string htmlMessage)
        {
            var folder = Path.Combine(
                _environment.ContentRootPath, "App_Data", "DevEmails");
            Directory.CreateDirectory(folder);

            var path = Path.Combine(
                folder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.html");
            await File.WriteAllTextAsync(path, htmlMessage, Encoding.UTF8);

            _logger.LogWarning(
                "SMTP is not configured, so the email \"{Subject}\" to {Email} was NOT sent. Open this file to see it: {Path}",
                subject, email, path);
        }
    }
}
