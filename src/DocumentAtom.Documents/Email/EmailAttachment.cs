namespace DocumentAtom.Documents.Email
{
    using System;

    /// <summary>
    /// Attachment to an email message.
    /// Content is read on demand so that attachments beyond the configured limits are never decoded.
    /// </summary>
    internal sealed class EmailAttachment
    {
        #region Public-Members

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Content type, if stated.
        /// </summary>
        public string? ContentType { get; set; } = null;

        /// <summary>
        /// Reads the content.  Null if the attachment is a message.
        /// </summary>
        public Func<byte[]>? ReadData { get; set; } = null;

        /// <summary>
        /// Reads the attached message.  Null if the attachment is not a message.
        /// </summary>
        public Func<EmailContent>? ReadMessage { get; set; } = null;

        #endregion
    }
}
