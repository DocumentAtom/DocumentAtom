namespace DocumentAtom.Core.Enums
{
    /// <summary>
    /// The part of a source document from which an atom was extracted.
    /// </summary>
    public enum AtomOriginEnum
    {
        /// <summary>
        /// Main body content.
        /// </summary>
        Body = 0,

        /// <summary>
        /// Presenter or speaker notes attached to a slide.
        /// </summary>
        Notes = 1,

        /// <summary>
        /// Reviewer comment or annotation.
        /// </summary>
        Comment = 2,

        /// <summary>
        /// Footnote.
        /// </summary>
        Footnote = 3,

        /// <summary>
        /// Endnote.
        /// </summary>
        Endnote = 4,

        /// <summary>
        /// Email message headers, such as subject, sender, and recipients.
        /// </summary>
        MessageHeader = 5,

        /// <summary>
        /// File attached to an email message, or content extracted from such a file.
        /// </summary>
        Attachment = 6
    }
}
