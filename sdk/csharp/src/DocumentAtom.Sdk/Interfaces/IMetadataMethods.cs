namespace DocumentAtom.Sdk.Interfaces
{
    using System.Threading;
    using System.Threading.Tasks;
    using DocumentAtom.Core.Metadata;

    /// <summary>
    /// Interface for document metadata methods.
    /// </summary>
    public interface IMetadataMethods
    {
        /// <summary>
        /// Detect the type of a document and read its metadata, such as title, author, and dates.
        /// </summary>
        /// <param name="data">File data as byte array.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Metadata, or null if the request failed.</returns>
        Task<DocumentMetadata?> Read(byte[] data, CancellationToken cancellationToken = default);
    }
}
