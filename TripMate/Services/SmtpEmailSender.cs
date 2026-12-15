using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;
using System.Text;

namespace TripMate.Services
{
    public sealed class SmtpEmailOptions
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string From { get; set; } = string.Empty;
        public string FromName { get; set; } = "TripMate";
        public int TimeoutSeconds { get; set; } = 15;
    }

    public sealed class SmtpEmailSender : IEmailSender
    {
        private readonly SmtpEmailOptions _options;

        public SmtpEmailSender(IOptions<SmtpEmailOptions> options)
        {
            _options = options.Value;
        }

        public async Task SendEmailAsync(
            string email,
            string subject,
            string htmlMessage)
        {
            if (string.IsNullOrWhiteSpace(_options.Host) ||
                _options.Port is < 1 or > 65535 ||
                string.IsNullOrWhiteSpace(_options.From))
            {
                throw new InvalidOperationException(
                    "SMTP is not configured. Set Email:Smtp:Host and Email:Smtp:From.");
            }

            using var message = new MailMessage
            {
                From = new MailAddress(
                    _options.From,
                    _options.FromName,
                    Encoding.UTF8),
                Subject = subject,
                SubjectEncoding = Encoding.UTF8,
                Body = htmlMessage,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };

            message.To.Add(new MailAddress(email));

            using var client = new SmtpClient(_options.Host, _options.Port)
            {
                EnableSsl = _options.EnableSsl,
                Timeout = Math.Clamp(_options.TimeoutSeconds, 5, 120) * 1000
            };

            if (!string.IsNullOrWhiteSpace(_options.Username))
            {
                client.Credentials = new NetworkCredential(
                    _options.Username,
                    _options.Password);
            }

            await client.SendMailAsync(message);
        }
    }
}
