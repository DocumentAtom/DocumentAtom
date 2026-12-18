namespace DocumentAtom.Testing.Shared
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Writes small OLE compound files, the container used by MSG, DOC, XLS, and PPT.
    /// </summary>
    internal static class OleWriter
    {
        private const int _SectorSize = 512;
        private const int _MiniSectorSize = 64;
        private const int _MiniCutoff = 4096;
        private const uint _EndOfChain = 0xFFFFFFFE;
        private const uint _Free = 0xFFFFFFFF;

        internal static byte[] Write(OleNode root)
        {
            List<OleNode> nodes = new List<OleNode>();
            Collect(root, nodes);

            List<uint> fat = new List<uint>();
            List<byte[]> sectors = new List<byte[]>();
            List<uint> miniFat = new List<uint>();
            MemoryStream mini = new MemoryStream();
            uint[] starts = new uint[nodes.Count];

            for (int i = 1; i < nodes.Count; i++)
            {
                byte[]? data = nodes[i].Data;
                starts[i] = data == null ? 0 : _EndOfChain;
                if (data == null || data.Length == 0) continue;

                if (data.Length >= _MiniCutoff)
                {
                    starts[i] = AddChain(data, fat, sectors);
                    continue;
                }

                starts[i] = (uint)miniFat.Count;
                int count = (data.Length + _MiniSectorSize - 1) / _MiniSectorSize;
                for (int j = 0; j < count; j++) miniFat.Add(j == count - 1 ? _EndOfChain : (uint)miniFat.Count + 1);
                mini.Write(data);
                mini.Write(new byte[count * _MiniSectorSize - data.Length]);
            }

            starts[0] = mini.Length > 0 ? AddChain(mini.ToArray(), fat, sectors) : _EndOfChain;
            uint miniFatStart = miniFat.Count > 0 ? AddChain(ToBytes(miniFat), fat, sectors) : _EndOfChain;
            uint miniFatCount = (uint)((miniFat.Count * 4 + _SectorSize - 1) / _SectorSize);
            uint directoryStart = AddChain(BuildDirectory(nodes, starts, (uint)mini.Length), fat, sectors);

            int fatSectors = 1;
            while (fatSectors * (_SectorSize / 4) < sectors.Count + fatSectors) fatSectors++;
            if (fatSectors > 109) throw new InvalidOperationException("The fixture is too large.");
            uint firstFat = (uint)sectors.Count;
            for (int i = 0; i < fatSectors; i++) fat.Add(0xFFFFFFFD);

            byte[] header = new byte[_SectorSize];
            new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }.CopyTo(header, 0);
            Put16(header, 24, 0x3E);
            Put16(header, 26, 3);
            Put16(header, 28, 0xFFFE);
            Put16(header, 30, 9);
            Put16(header, 32, 6);
            Put32(header, 44, (uint)fatSectors);
            Put32(header, 48, directoryStart);
            Put32(header, 56, _MiniCutoff);
            Put32(header, 60, miniFatStart);
            Put32(header, 64, miniFatCount);
            Put32(header, 68, _EndOfChain);
            for (int i = 0; i < 109; i++) Put32(header, 76 + i * 4, i < fatSectors ? firstFat + (uint)i : _Free);

            MemoryStream ret = new MemoryStream();
            ret.Write(header);
            foreach (byte[] sector in sectors) ret.Write(sector);
            byte[] table = ToBytes(fat);
            ret.Write(table);
            return ret.ToArray();
        }

        private static void Collect(OleNode node, List<OleNode> nodes)
        {
            nodes.Add(node);
            foreach (OleNode child in node.Children) Collect(child, nodes);
        }

        private static uint AddChain(byte[] data, List<uint> fat, List<byte[]> sectors)
        {
            uint start = (uint)sectors.Count;
            for (int i = 0; i < data.Length; i += _SectorSize)
            {
                byte[] sector = new byte[_SectorSize];
                Array.Copy(data, i, sector, 0, Math.Min(_SectorSize, data.Length - i));
                sectors.Add(sector);
                fat.Add(i + _SectorSize >= data.Length ? _EndOfChain : (uint)sectors.Count);
            }

            return start;
        }

        private static byte[] ToBytes(List<uint> values)
        {
            int length = Math.Max(1, (values.Count * 4 + _SectorSize - 1) / _SectorSize) * _SectorSize;
            byte[] ret = new byte[length];
            for (int i = 0; i < length / 4; i++) Put32(ret, i * 4, i < values.Count ? values[i] : _Free);
            return ret;
        }

        private static byte[] BuildDirectory(List<OleNode> nodes, uint[] starts, uint miniSize)
        {
            byte[] ret = new byte[(nodes.Count * 128 + _SectorSize - 1) / _SectorSize * _SectorSize];

            for (int i = 0; i < ret.Length / 128; i++)
            {
                int offset = i * 128;
                Put32(ret, offset + 68, _Free);
                Put32(ret, offset + 72, _Free);
                Put32(ret, offset + 76, _Free);
                if (i >= nodes.Count) continue;

                OleNode node = nodes[i];
                byte[] name = Encoding.Unicode.GetBytes(node.Name);
                name.CopyTo(ret, offset);
                Put16(ret, offset + 64, (ushort)(name.Length + 2));
                ret[offset + 66] = (byte)(i == 0 ? 5 : node.Data == null ? 1 : 2);
                ret[offset + 67] = 1;

                if (node.Children.Count > 0) Put32(ret, offset + 76, (uint)nodes.IndexOf(node.Children[0]));
                Put32(ret, offset + 116, starts[i]);
                Put32(ret, offset + 120, i == 0 ? miniSize : (uint)(node.Data?.Length ?? 0));
            }

            // Siblings form a tree, which is written here as a list
            foreach (OleNode node in nodes)
            {
                for (int i = 0; i + 1 < node.Children.Count; i++)
                    Put32(ret, nodes.IndexOf(node.Children[i]) * 128 + 72, (uint)nodes.IndexOf(node.Children[i + 1]));
            }

            return ret;
        }

        private static void Put16(byte[] data, int offset, ushort value)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset), value);
        }

        private static void Put32(byte[] data, int offset, uint value)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset), value);
        }
    }
}
