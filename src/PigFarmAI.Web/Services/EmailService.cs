
using System;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PigFarmAI.Web.Services
{
    // ==========================================
    // EMAIL SENDER INTERFACE
    // ==========================================

    public interface IAppEmailSender
    {
        Task SendAsync(
            string toEmail,
            string subject,
            string htmlBody);
    }

    // ==========================================
    // GMAIL SMTP EMAIL SERVICE
    // ==========================================

    public class EmailSender : IAppEmailSender, IEmailSender
    {
        private readonly SmtpOptions _options;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(
            IOptions<SmtpOptions> options,
            ILogger<EmailSender> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        Task IEmailSender.SendEmailAsync(string email, string subject, string htmlMessage)
            => SendAsync(email, subject, htmlMessage);

        public async Task SendAsync(
            string toEmail,
            string subject,
            string htmlBody)
        {
            // 1. Kiểm tra thông tin SMTP
            if (string.IsNullOrWhiteSpace(_options.Host) ||
                string.IsNullOrWhiteSpace(_options.Username) ||
                string.IsNullOrWhiteSpace(_options.Password) ||
                string.IsNullOrWhiteSpace(_options.FromEmail))
            {
                throw new InvalidOperationException(
                    "Cấu hình SMTP chưa đầy đủ. " +
                    "Vui lòng kiểm tra appsettings.json " +
                    "và User Secrets.");
            }

            if (_options.Port < 1 || _options.Port > 65535)
            {
                throw new InvalidOperationException(
                    "SMTP Port không hợp lệ.");
            }

            if (!MailAddress.TryCreate(toEmail, out _))
            {
                throw new ArgumentException(
                    "Địa chỉ email người nhận không hợp lệ.",
                    nameof(toEmail));
            }

            // 2. Tạo email HTML
            using var message = new MailMessage
            {
                From = new MailAddress(
                    _options.FromEmail,
                    _options.FromName),

                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8
            };

            message.To.Add(toEmail);

            // 3. Khởi tạo Gmail SMTP Client
            using var client = new SmtpClient(
                _options.Host,
                _options.Port)
            {
                EnableSsl = _options.EnableSsl,

                Credentials = new NetworkCredential(
                    _options.Username,
                    _options.Password),

                DeliveryMethod =
                    SmtpDeliveryMethod.Network,

                UseDefaultCredentials = false,

                Timeout = 30000
            };

            // 4. Gửi email
            try
            {
                await client.SendMailAsync(message);

                _logger.LogInformation(
                    "SMTP accepted an email message for delivery.");
            }
            catch (SmtpException ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể gửi email qua SMTP. Status: {StatusCode}",
                    ex.StatusCode);

                throw new InvalidOperationException(
                    "Không thể gửi email qua SMTP. " +
                    "Vui lòng kiểm tra SMTP hoặc thử lại sau.",
                    ex);
            }
        }
    }

    // ==========================================
    // SMTP CONFIGURATION OPTIONS
    // ==========================================

    public class SmtpOptions
    {
        public string Host { get; set; } = "";

        public int Port { get; set; } = 587;

        public bool EnableSsl { get; set; } = true;

        public string Username { get; set; } = "";

        public string Password { get; set; } = "";

        public string FromEmail { get; set; } = "";

        public string FromName { get; set; } = "PigFarmAI";
    }
}
