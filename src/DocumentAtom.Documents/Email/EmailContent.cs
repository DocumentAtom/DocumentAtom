namespace DocumentAtom.Documents.Email
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Content of an email message, independent of the format in which it was stored.
    /// </summary>
    internal sealed class EmailContent
    {
        #region Public-Members

        /// <summary>
        /// Subject.
        /// </summary>
        public string? Subject { get; set; } = null;

        /// <summary>
        /// Sender.
        /// </summary>
        public string? From { get; set; } = null;

        /// <summary>
        /// Primary recipients.
        /// </summary>
        public string? To { get; set; } = null;

        /// <summary>
        /// Carbon copy recipients.
        /// </summary>
        public string? Cc { get; set; } = null;

        /// <summary>
        /// Date.
        /// </summary>
        public DateTimeOffset? Date { get; set; } = null;

        /// <summary>
        /// Message identifier.
        /// </summary>
        public string? MessageId { get; set; } = null;

        /// <summary>
        /// Identifier of the message to which this message replies.
        /// </summary>
        public string? InReplyTo { get; set; } = null;

        /// <summary>
        /// Identifiers of the earlier messages in the conversation.
        /// </summary>
        public string? References { get; set; } = null;

        /// <summary>
        /// Body sections, in order.
        /// </summary>
        public List<EmailBody> Bodies { get; } = new List<EmailBody>();

        /// <summary>
        /// Attachments, in order.
        /// </summary>
        public List<EmailAttachment> Attachments { get; } = new List<EmailAttachment>();

        #endregion

        #region Public-Methods

        /// <summary>
        /// Get the header fields that have values.
        /// </summary>
        /// <returns>Field names and values, in display order.</returns>
        public Dictionary<string, string> GetHeaders()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            Add(ret, "Subject", Subject);
            Add(ret, "From", From);
            Add(ret, "To", To);
            Add(ret, "Cc", Cc);
            Add(ret, "Date", Date?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
            Add(ret, "Message-ID", MessageId);
            Add(ret, "In-Reply-To", InReplyTo);
            Add(ret, "References", References);
            return ret;
        }

        #endregion

        #region Private-Methods

        private static void Add(Dictionary<string, string> headers, string name, string? value)
        {
            if (value == null) return;

            // Each field occupies one line, so a value must not be able to start another
            StringBuilder sb = new StringBuilder(value.Length);
            foreach (char c in value) sb.Append(Char.IsControl(c) ? ' ' : c);

            string clean = sb.ToString().Trim();
            if (clean.Length > 0) headers[name] = clean;
        }

        #endregion
    }
}
