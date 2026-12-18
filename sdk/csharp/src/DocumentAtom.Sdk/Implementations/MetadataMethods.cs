namespace DocumentAtom.Sdk.Implementations
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using DocumentAtom.Core.Api;
    using DocumentAtom.Core.Metadata;
    using DocumentAtom.Sdk.Interfaces;

    /// <summary>
    /// Implementation of document metadata methods.
    /// </summary>
    public class MetadataMethods : IMetadataMethods
    {
        #region Private-Members

        private readonly DocumentAtomSdk _Sdk;

        #endregion

        #region Constructors

        /// <summary>
        /// Initialize the metadata methods implementation.
        /// </summary>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        public MetadataMethods(DocumentAtomSdk sdk)
        {
            _Sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<DocumentMetadata?> Read(byte[] data, CancellationToken cancellationToken = default)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            AtomRequest request = new AtomRequest { Data = Convert.ToBase64String(data) };
            return await _Sdk.PostJsonAsync<DocumentMetadata>(_Sdk.Endpoint + "/metadata", request, cancellationToken).ConfigureAwait(false);
        }

        #endregion
    }
}
