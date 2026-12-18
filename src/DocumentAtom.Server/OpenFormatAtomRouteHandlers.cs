namespace DocumentAtom.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Documents.Email;
    using DocumentAtom.Documents.Epub;
    using DocumentAtom.Documents.Image;
    using DocumentAtom.Documents.Metadata;
    using DocumentAtom.Documents.OpenDocument;
    using WatsonWebserver.Core;

    /// <summary>
    /// Routes for email, EPUB, and OpenDocument files, and for document metadata.
    /// </summary>
    internal sealed class OpenFormatAtomRouteHandlers
    {
        private readonly ServerRuntimeContext _Context;
        private readonly AtomRequestProcessor _Processor;

        public OpenFormatAtomRouteHandlers(ServerRuntimeContext context, AtomRequestProcessor processor)
        {
            _Context = context;
            _Processor = processor;
        }

        public async Task EmailAtomRoute(HttpContextBase ctx)
        {
            AtomRouteRequest request = await ReadRequest(ctx).ConfigureAwait(false);
            if (request == null) return;

            EmailProcessorSettings settings = _Processor.ApplyApiSettings(new EmailProcessorSettings(), request.Settings);
            await SendAtoms(ctx, request, settings, () => new EmailProcessor(settings, GetImageSettings(request, settings))).ConfigureAwait(false);
        }

        public async Task EpubAtomRoute(HttpContextBase ctx)
        {
            AtomRouteRequest request = await ReadRequest(ctx).ConfigureAwait(false);
            if (request == null) return;

            EpubProcessorSettings settings = _Processor.ApplyApiSettings(new EpubProcessorSettings(), request.Settings);
            await SendAtoms(ctx, request, settings, () => new EpubProcessor(settings, GetImageSettings(request, settings))).ConfigureAwait(false);
        }

        public async Task OdpAtomRoute(HttpContextBase ctx)
        {
            AtomRouteRequest request = await ReadRequest(ctx).ConfigureAwait(false);
            if (request == null) return;

            OdpProcessorSettings settings = _Processor.ApplyApiSettings(new OdpProcessorSettings(), request.Settings);
            await SendAtoms(ctx, request, settings, () => new OdpProcessor(settings, GetImageSettings(request, settings))).ConfigureAwait(false);
        }

        public async Task OdsAtomRoute(HttpContextBase ctx)
        {
            AtomRouteRequest request = await ReadRequest(ctx).ConfigureAwait(false);
            if (request == null) return;

            OdsProcessorSettings settings = _Processor.ApplyApiSettings(new OdsProcessorSettings(), request.Settings);
            await SendAtoms(ctx, request, settings, () => new OdsProcessor(settings, GetImageSettings(request, settings))).ConfigureAwait(false);
        }

        public async Task OdtAtomRoute(HttpContextBase ctx)
        {
            AtomRouteRequest request = await ReadRequest(ctx).ConfigureAwait(false);
            if (request == null) return;

            OdtProcessorSettings settings = _Processor.ApplyApiSettings(new OdtProcessorSettings(), request.Settings);
            await SendAtoms(ctx, request, settings, () => new OdtProcessor(settings, GetImageSettings(request, settings))).ConfigureAwait(false);
        }

        public async Task MetadataRoute(HttpContextBase ctx)
        {
            AtomRouteRequest request = await ReadRequest(ctx).ConfigureAwait(false);
            if (request == null) return;

            ctx.Response.StatusCode = 200;
            await ctx.Response.Send(_Context.Serializer.SerializeJson(DocumentMetadataReader.Read(request.Data), true)).ConfigureAwait(false);
        }

        private async Task<AtomRouteRequest> ReadRequest(HttpContextBase ctx)
        {
            ApiErrorResponse error;

            try
            {
                AtomRouteRequest request = _Processor.ParseRequest(ctx);
                if (request.Data != null && request.Data.Length > 0) return request;
                error = new ApiErrorResponse(ApiErrorEnum.BadRequest, null, "Data is required and must not be empty.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "RequestBodyMissing")
            {
                error = new ApiErrorResponse(ApiErrorEnum.RequestBodyMissing, null, "No request body found.");
            }
            catch (Exception ex)
            {
                error = new ApiErrorResponse(ApiErrorEnum.BadRequest, null, "Deserialization error: " + ex.Message);
            }

            ctx.Response.StatusCode = 400;
            await ctx.Response.Send(_Context.Serializer.SerializeJson(error, true)).ConfigureAwait(false);
            return null;
        }

        private ImageProcessorSettings GetImageSettings(AtomRouteRequest request, ProcessorSettingsBase settings)
        {
            return settings.ExtractAtomsFromImages ? _Processor.BuildImageSettings(request.Settings) : null;
        }

        private async Task SendAtoms(HttpContextBase ctx, AtomRouteRequest request, ProcessorSettingsBase settings, Func<ProcessorBase> createProcessor)
        {
            using (ProcessorBase processor = createProcessor())
            {
                List<Atom> atoms = processor.Extract(request.Data).ToList();
                _Processor.ApplyChunking(atoms, settings.Chunking);

                ctx.Response.StatusCode = 200;
                await ctx.Response.Send(_Context.Serializer.SerializeJson(atoms, true)).ConfigureAwait(false);
            }
        }
    }
}
