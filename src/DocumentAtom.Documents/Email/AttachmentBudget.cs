namespace DocumentAtom.Documents.Email
{
    /// <summary>
    /// Amount of attachment processing that remains, shared by a message and every message nested within it.
    /// </summary>
    internal sealed class AttachmentBudget
    {
        #region Public-Members

        /// <summary>
        /// Attachments.
        /// </summary>
        public int Count { get; set; } = 0;

        /// <summary>
        /// Bytes.
        /// </summary>
        public long Bytes { get; set; } = 0;

        /// <summary>
        /// Decompressed bytes, for archive-based attachments.
        /// </summary>
        public long ArchiveBytes { get; set; } = 0;

        /// <summary>
        /// True if decompressed bytes are not limited.
        /// </summary>
        public bool UnlimitedArchiveBytes { get; set; } = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings.</param>
        public AttachmentBudget(EmailProcessorSettings settings)
        {
            Count = settings.MaxAttachmentCount;
            Bytes = settings.MaxAttachmentBytes;
            ArchiveBytes = settings.MaxArchiveBytes;
            UnlimitedArchiveBytes = settings.MaxArchiveBytes == 0;
        }

        #endregion
    }
}
