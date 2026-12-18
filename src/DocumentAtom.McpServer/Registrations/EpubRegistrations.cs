namespace DocumentAtom.McpServer.Registrations
{
    using System;
    using System.Text.Json;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.McpServer.Classes;
    using DocumentAtom.Sdk;
    using SerializationHelper;
    using Voltaic;

    /// <summary>
    /// Registration methods for EPUB operations.
    /// </summary>
    public static class EpubRegistrations
    {
        #region HTTP-Tools

        /// <summary>
        /// Registers EPUB tools on HTTP server.
        /// </summary>
        /// <param name="server">HTTP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterHttpTools(McpHttpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterTool(
                "epub_process",
                "Process an EPUB publication and extract atoms",
                new
                {
                    type = "object",
                    properties = new
                    {
                        data = new { type = "string", description = "Base64-encoded EPUB data" },
                        extractOcr = new { type = "boolean", description = "Whether to extract text from images using OCR (default: false)" },
                        tesseractLanguage = new { type = "string", description = "Tesseract languages for OCR, for example eng or eng+deu (default: the language configured on the DocumentAtom server)" }
                    },
                    required = new[] { "data" }
                },
                (args) => ProcessEpub(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region TCP-Methods

        /// <summary>
        /// Registers EPUB methods on TCP server.
        /// </summary>
        /// <param name="server">TCP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterTcpMethods(McpTcpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("epub_process", (args) => ProcessEpub(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region WebSocket-Methods

        /// <summary>
        /// Registers EPUB methods on WebSocket server.
        /// </summary>
        /// <param name="server">WebSocket server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterWebSocketMethods(McpWebsocketsServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("epub_process", (args) => ProcessEpub(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region Private-Methods

        private static string ProcessEpub(JsonElement args, DocumentAtomSdk sdk, Serializer serializer)
        {
            byte[] data = DocumentAtomMcpServerHelpers.GetDataRequired(args, "EPUB");
            List<Atom>? atoms = sdk.Atom.ProcessEpub(data, DocumentAtomMcpServerHelpers.GetOcrSettings(args)).GetAwaiter().GetResult();
            return serializer.SerializeJson(atoms, true);
        }

        #endregion
    }
}
