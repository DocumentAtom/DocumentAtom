namespace DocumentAtom.Documents.Email
{
    /// <summary>
    /// One section of the body of an email message, in one or more equivalent forms.
    /// </summary>
    internal sealed class EmailBody
    {
        #region Public-Members

        /// <summary>
        /// Plain text form.
        /// </summary>
        public string? Text { get; set; } = null;

        /// <summary>
        /// HTML form.
        /// </summary>
        public string? Html { get; set; } = null;

        /// <summary>
        /// Rich text form.
        /// </summary>
        public byte[]? Rtf { get; set; } = null;

        #endregion
    }
}
