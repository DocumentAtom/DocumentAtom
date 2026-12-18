namespace DocumentAtom.Documents.Email
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using MimeKit;

    /// <summary>
    /// Reads email messages in Internet Message Format (EML).
    /// </summary>
    internal static class EmlReader
    {
        #region Private-Members

        // Parts nested more deeply than this are treated as opaque by the parser
        private static readonly int _MaxMimeDepth = 64;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read a message.
        /// </summary>
        /// <param name="data">Data.</param>
        /// <returns>Message.</returns>
        /// <exception cref="InvalidDataException">Thrown when the data is not an email message.</exception>
        public static EmailContent Read(byte[] data)
        {
            MimeMessage message;

            try
            {
                ParserOptions options = ParserOptions.Default.Clone();
                options.MaxMimeDepth = _MaxMimeDepth;
                message = MimeMessage.Load(options, new MemoryStream(data, false));
            }
            catch (FormatException e)
            {
                throw new InvalidDataException("The file is not an email message: " + e.Message, e);
            }

            if (message.Headers.Count == 0) throw new InvalidDataException("The file is not an email message: it has no header fields.");
            return Convert(message);
        }

        #endregion

        #region Private-Methods

        private static EmailContent Convert(MimeMessage message)
        {
            EmailContent ret = new EmailContent
            {
                Subject = message.Subject,
                From = message.From.Count > 0 ? message.From.ToString() : message.Sender?.ToString(),
                To = message.To.ToString(),
                Cc = message.Cc.ToString(),
                MessageId = message.MessageId,
                InReplyTo = message.InReplyTo,
                References = message.References.Count > 0 ? String.Join(" ", message.References) : null
            };

            // A missing or unreadable date is reported by the parser as the minimum value
            if (message.Headers.Contains(HeaderId.Date) && message.Date != DateTimeOffset.MinValue) ret.Date = message.Date;

            if (message.Body != null) ReadEntity(message.Body, ret.Bodies, ret.Attachments);
            return ret;
        }

        private static void ReadEntity(MimeEntity entity, List<EmailBody> bodies, List<EmailAttachment> attachments)
        {
            if (entity is MultipartAlternative alternative)
            {
                ReadAlternative(alternative, bodies, attachments);
            }
            else if (entity is Multipart multipart)
            {
                foreach (MimeEntity child in multipart) ReadEntity(child, bodies, attachments);
            }
            else if (entity is MessagePart messagePart)
            {
                MimeMessage? attached = messagePart.Message;
                string name = messagePart.ContentDisposition?.FileName ?? messagePart.ContentType.Name ?? attached?.Subject ?? "message";

                attachments.Add(new EmailAttachment
                {
                    Name = name,
                    ContentType = messagePart.ContentType.MimeType,
                    ReadMessage = () => attached != null ? Convert(attached) : throw new InvalidDataException("The attached message is empty.")
                });
            }
            else if (entity is TextPart text && !text.IsAttachment && (text.IsPlain || text.IsHtml))
            {
                bodies.Add(text.IsHtml ? new EmailBody { Html = text.Text } : new EmailBody { Text = text.Text });
            }
            else if (entity is MimePart part)
            {
                attachments.Add(new EmailAttachment
                {
                    Name = part.FileName ?? part.ContentId ?? "attachment",
                    ContentType = part.ContentType.MimeType,
                    ReadData = () => Decode(part)
                });
            }
        }

        private static void ReadAlternative(MultipartAlternative alternative, List<EmailBody> bodies, List<EmailAttachment> attachments)
        {
            // The children are renditions of the same content, so together they make a single body section
            List<EmailBody> renditions = new List<EmailBody>();
            foreach (MimeEntity child in alternative) ReadEntity(child, renditions, attachments);

            List<string> text = renditions.Where(r => !String.IsNullOrWhiteSpace(r.Text)).Select(r => r.Text!).ToList();
            List<string> html = renditions.Where(r => !String.IsNullOrWhiteSpace(r.Html)).Select(r => r.Html!).ToList();
            if (text.Count == 0 && html.Count == 0) return;

            bodies.Add(new EmailBody
            {
                Text = text.Count > 0 ? String.Join("\n\n", text) : null,
                Html = html.Count > 0 ? String.Join("\n", html) : null
            });
        }

        private static byte[] Decode(MimePart part)
        {
            if (part.Content == null) return Array.Empty<byte>();

            using (MemoryStream ms = new MemoryStream())
            {
                part.Content.DecodeTo(ms);
                return ms.ToArray();
            }
        }

        #endregion
    }
}
