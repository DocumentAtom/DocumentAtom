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
    /// Registration methods for OpenDocument operations.
    /// </summary>
    public static class OpenDocumentRegistrations
    {
        #region HTTP-Tools

        /// <summary>
        /// Registers OpenDocument tools on HTTP server.
        /// </summary>
        /// <param name="server">HTTP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterHttpTools(McpHttpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterTool(
                "odt_process",
                "Process an OpenDocument text document and extract atoms",
                new
                {
                    type = "object",
                    properties = new
                    {
                        data = new { type = "string", description = "Base64-encoded ODT document data" },
                        extractOcr = new { type = "boolean", description = "Whether to extract text from images using OCR (default: false)" },
                        tesseractLanguage = new { type = "string", description = "Tesseract languages for OCR, for example eng or eng+deu (default: the language configured on the DocumentAtom server)" }
                    },
                    required = new[] { "data" }
                },
                (args) => ProcessOdt(args.ToJsonElement(), sdk, serializer));

            server.RegisterTool(
                "ods_process",
                "Process an OpenDocument spreadsheet and extract atoms",
                new
                {
                    type = "object",
                    properties = new
                    {
                        data = new { type = "string", description = "Base64-encoded ODS spreadsheet data" },
                        extractOcr = new { type = "boolean", description = "Whether to extract text from images using OCR (default: false)" },
                        tesseractLanguage = new { type = "string", description = "Tesseract languages for OCR, for example eng or eng+deu (default: the language configured on the DocumentAtom server)" }
                    },
                    required = new[] { "data" }
                },
                (args) => ProcessOds(args.ToJsonElement(), sdk, serializer));

            server.RegisterTool(
                "odp_process",
                "Process an OpenDocument presentation, including speaker notes, and extract atoms",
                new
                {
                    type = "object",
                    properties = new
                    {
                        data = new { type = "string", description = "Base64-encoded ODP presentation data" },
                        extractOcr = new { type = "boolean", description = "Whether to extract text from images using OCR (default: false)" },
                        tesseractLanguage = new { type = "string", description = "Tesseract languages for OCR, for example eng or eng+deu (default: the language configured on the DocumentAtom server)" }
                    },
                    required = new[] { "data" }
                },
                (args) => ProcessOdp(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region TCP-Methods

        /// <summary>
        /// Registers OpenDocument methods on TCP server.
        /// </summary>
        /// <param name="server">TCP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterTcpMethods(McpTcpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("odt_process", (args) => ProcessOdt(args.ToJsonElement(), sdk, serializer));
            server.RegisterMethod("ods_process", (args) => ProcessOds(args.ToJsonElement(), sdk, serializer));
            server.RegisterMethod("odp_process", (args) => ProcessOdp(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region WebSocket-Methods

        /// <summary>
        /// Registers OpenDocument methods on WebSocket server.
        /// </summary>
        /// <param name="server">WebSocket server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterWebSocketMethods(McpWebsocketsServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("odt_process", (args) => ProcessOdt(args.ToJsonElement(), sdk, serializer));
            server.RegisterMethod("ods_process", (args) => ProcessOds(args.ToJsonElement(), sdk, serializer));
            server.RegisterMethod("odp_process", (args) => ProcessOdp(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region Private-Methods

        private static string ProcessOdt(JsonElement args, DocumentAtomSdk sdk, Serializer serializer)
        {
            byte[] data = DocumentAtomMcpServerHelpers.GetDataRequired(args, "ODT document");
            List<Atom>? atoms = sdk.Atom.ProcessOdt(data, DocumentAtomMcpServerHelpers.GetOcrSettings(args)).GetAwaiter().GetResult();
            return serializer.SerializeJson(atoms, true);
        }

        private static string ProcessOds(JsonElement args, DocumentAtomSdk sdk, Serializer serializer)
        {
            byte[] data = DocumentAtomMcpServerHelpers.GetDataRequired(args, "ODS spreadsheet");
            List<Atom>? atoms = sdk.Atom.ProcessOds(data, DocumentAtomMcpServerHelpers.GetOcrSettings(args)).GetAwaiter().GetResult();
            return serializer.SerializeJson(atoms, true);
        }

        private static string ProcessOdp(JsonElement args, DocumentAtomSdk sdk, Serializer serializer)
        {
            byte[] data = DocumentAtomMcpServerHelpers.GetDataRequired(args, "ODP presentation");
            List<Atom>? atoms = sdk.Atom.ProcessOdp(data, DocumentAtomMcpServerHelpers.GetOcrSettings(args)).GetAwaiter().GetResult();
            return serializer.SerializeJson(atoms, true);
        }

        #endregion
    }
}
