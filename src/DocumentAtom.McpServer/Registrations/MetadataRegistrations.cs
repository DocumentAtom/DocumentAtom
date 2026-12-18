namespace DocumentAtom.McpServer.Registrations
{
    using System;
    using System.Text.Json;
    using DocumentAtom.Core.Metadata;
    using DocumentAtom.McpServer.Classes;
    using DocumentAtom.Sdk;
    using SerializationHelper;
    using Voltaic;

    /// <summary>
    /// Registration methods for metadata operations.
    /// </summary>
    public static class MetadataRegistrations
    {
        #region HTTP-Tools

        /// <summary>
        /// Registers metadata tools on HTTP server.
        /// </summary>
        /// <param name="server">HTTP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterHttpTools(McpHttpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterTool(
                "metadata_read",
                "Read document metadata such as title, author, and creation and modification times",
                new
                {
                    type = "object",
                    properties = new
                    {
                        data = new { type = "string", description = "Base64-encoded document data" }
                    },
                    required = new[] { "data" }
                },
                (args) => ReadMetadata(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region TCP-Methods

        /// <summary>
        /// Registers metadata methods on TCP server.
        /// </summary>
        /// <param name="server">TCP server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterTcpMethods(McpTcpServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("metadata_read", (args) => ReadMetadata(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region WebSocket-Methods

        /// <summary>
        /// Registers metadata methods on WebSocket server.
        /// </summary>
        /// <param name="server">WebSocket server instance.</param>
        /// <param name="sdk">DocumentAtom SDK instance.</param>
        /// <param name="serializer">Serializer instance.</param>
        public static void RegisterWebSocketMethods(McpWebsocketsServer server, DocumentAtomSdk sdk, Serializer serializer)
        {
            server.RegisterMethod("metadata_read", (args) => ReadMetadata(args.ToJsonElement(), sdk, serializer));
        }

        #endregion

        #region Private-Methods

        private static string ReadMetadata(JsonElement args, DocumentAtomSdk sdk, Serializer serializer)
        {
            byte[] data = DocumentAtomMcpServerHelpers.GetDataRequired(args, "Document");
            DocumentMetadata? metadata = sdk.Metadata.Read(data).GetAwaiter().GetResult();
            return serializer.SerializeJson(metadata, true);
        }

        #endregion
    }
}
