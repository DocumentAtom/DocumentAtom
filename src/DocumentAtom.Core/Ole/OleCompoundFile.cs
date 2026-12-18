namespace DocumentAtom.Core.Ole
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;

    /// <summary>
    /// Read-only reader for OLE compound files (MS-CFB), the container shared by the DOC, XLS, PPT, and MSG formats.
    /// Input is treated as untrusted: sector chains are checked for cycles and every offset is validated.
    /// Instances are immutable after construction and can be read from multiple threads.
    /// </summary>
    internal sealed class OleCompoundFile
    {
        #region Public-Members

        /// <summary>
        /// Root storage.
        /// </summary>
        public OleEntry Root { get; private set; }

        #endregion

        #region Private-Members

        private const uint _MaxRegularSector = 0xFFFFFFFA;
        private const uint _NoStream = 0xFFFFFFFF;
        private const int _DirectoryEntrySize = 128;
        private const int _HeaderDifatCount = 109;
        private const int _MaxStorageDepth = 128;

        private static readonly byte[] _Signature = new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 };

        private readonly byte[] _Data;
        private readonly int _SectorSize;
        private readonly int _MiniSectorSize = 64;
        private readonly uint _MiniStreamCutoff;
        private readonly uint[] _Fat;
        private readonly uint[] _MiniFat;
        private readonly byte[] _MiniStream;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Parse an OLE compound file.
        /// </summary>
        /// <param name="data">File data.</param>
        /// <exception cref="InvalidDataException">Thrown when the data is not a valid compound file.</exception>
        public OleCompoundFile(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            if (!HasSignature(data) || data.Length < 512) throw new InvalidDataException("The data is not an OLE compound file.");

            _Data = data;

            int sectorShift = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(30));
            int miniSectorShift = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(32));
            if ((sectorShift != 9 && sectorShift != 12) || miniSectorShift != 6)
                throw new InvalidDataException("The OLE compound file uses an unsupported sector size.");

            _SectorSize = 1 << sectorShift;
            uint directoryStart = ReadHeader(48);
            _MiniStreamCutoff = ReadHeader(56);
            uint miniFatStart = ReadHeader(60);

            _Fat = ReadFat();
            _MiniFat = ToUInt32Array(ReadChain(miniFatStart, null));

            byte[] directory = ReadChain(directoryStart, null);
            if (directory.Length < _DirectoryEntrySize) throw new InvalidDataException("The OLE compound file has no directory.");

            Root = ReadDirectoryEntry(directory, 0);
            Root.IsStorage = true;
            _MiniStream = ReadChain(Root.StartSector, Root.Size);

            HashSet<uint> visited = new HashSet<uint> { 0 };
            ReadChildren(directory, 0, Root, visited, 0);
        }

        /// <summary>
        /// Determine whether data begins with the OLE compound file signature.
        /// </summary>
        /// <param name="data">Data.</param>
        /// <returns>True if the signature is present.</returns>
        public static bool HasSignature(byte[] data)
        {
            return data != null && data.Length >= _Signature.Length && data.AsSpan(0, _Signature.Length).SequenceEqual(_Signature);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read a stream.
        /// </summary>
        /// <param name="entry">Stream entry.</param>
        /// <returns>Stream data.</returns>
        /// <exception cref="InvalidDataException">Thrown when the stream is corrupt.</exception>
        public byte[] ReadStream(OleEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (entry.IsStorage) throw new ArgumentException("The entry is a storage, not a stream.", nameof(entry));
            if (entry.Size == 0) return Array.Empty<byte>();
            if (entry.Size > _Data.Length) throw new InvalidDataException("The OLE stream '" + entry.Name + "' is larger than the file that contains it.");

            byte[] result = entry.Size < _MiniStreamCutoff
                ? ReadMiniChain(entry.StartSector, entry.Size)
                : ReadChain(entry.StartSector, entry.Size);

            if (result.Length < entry.Size) throw new InvalidDataException("The OLE stream '" + entry.Name + "' is truncated.");
            return result;
        }

        #endregion

        #region Private-Methods

        private uint ReadHeader(int offset)
        {
            return BinaryPrimitives.ReadUInt32LittleEndian(_Data.AsSpan(offset));
        }

        private long SectorOffset(uint sector)
        {
            return ((long)sector + 1) * _SectorSize;
        }

        private uint[] ReadFat()
        {
            int maxSectors = (_Data.Length / _SectorSize) + 1;
            List<uint> fatSectors = new List<uint>();

            for (int i = 0; i < _HeaderDifatCount; i++)
            {
                uint sector = ReadHeader(76 + (i * 4));
                if (sector < _MaxRegularSector) fatSectors.Add(sector);
            }

            uint difatSector = ReadHeader(68);
            int difatCount = 0;

            while (difatSector < _MaxRegularSector)
            {
                if (++difatCount > maxSectors) throw new InvalidDataException("The OLE compound file has a cyclic sector table.");

                uint[] values = ToUInt32Array(ReadSector(difatSector));
                for (int i = 0; i < values.Length - 1; i++)
                {
                    if (values[i] < _MaxRegularSector) fatSectors.Add(values[i]);
                }

                difatSector = values[values.Length - 1];
            }

            if (fatSectors.Count > maxSectors) throw new InvalidDataException("The OLE compound file has an invalid sector table.");

            int entriesPerSector = _SectorSize / 4;
            uint[] fat = new uint[fatSectors.Count * entriesPerSector];
            for (int i = 0; i < fatSectors.Count; i++)
            {
                ToUInt32Array(ReadSector(fatSectors[i])).CopyTo(fat, i * entriesPerSector);
            }

            return fat;
        }

        private byte[] ReadSector(uint sector)
        {
            long offset = SectorOffset(sector);
            if (offset >= _Data.Length) throw new InvalidDataException("The OLE compound file refers to a sector beyond the end of the file.");

            // The last sector of a file can legitimately be short
            byte[] result = new byte[_SectorSize];
            Array.Copy(_Data, offset, result, 0, Math.Min(_SectorSize, _Data.Length - offset));
            return result;
        }

        private byte[] ReadChain(uint start, long? size)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                uint sector = start;
                int count = 0;

                while (sector < _MaxRegularSector && (size == null || ms.Length < size.Value))
                {
                    if (sector >= _Fat.Length || ++count > _Fat.Length) throw new InvalidDataException("The OLE compound file has an invalid sector chain.");
                    ms.Write(ReadSector(sector), 0, _SectorSize);
                    sector = _Fat[sector];
                }

                if (size != null && ms.Length > size.Value) ms.SetLength(size.Value);
                return ms.ToArray();
            }
        }

        private byte[] ReadMiniChain(uint start, long size)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                uint sector = start;
                int count = 0;

                while (sector < _MaxRegularSector && ms.Length < size)
                {
                    long offset = (long)sector * _MiniSectorSize;
                    if (sector >= _MiniFat.Length || ++count > _MiniFat.Length || offset >= _MiniStream.Length)
                        throw new InvalidDataException("The OLE compound file has an invalid short sector chain.");

                    ms.Write(_MiniStream, (int)offset, (int)Math.Min(_MiniSectorSize, _MiniStream.Length - offset));
                    sector = _MiniFat[sector];
                }

                if (ms.Length > size) ms.SetLength(size);
                return ms.ToArray();
            }
        }

        private OleEntry ReadDirectoryEntry(byte[] directory, uint index)
        {
            ReadOnlySpan<byte> raw = directory.AsSpan((int)index * _DirectoryEntrySize, _DirectoryEntrySize);
            int nameBytes = BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(64));
            nameBytes = Math.Max(0, Math.Min(nameBytes, 64) - 2);

            long size = BinaryPrimitives.ReadInt64LittleEndian(raw.Slice(120));
            if (_SectorSize == 512) size &= 0xFFFFFFFFL;
            if (size < 0) throw new InvalidDataException("The OLE compound file has an invalid stream size.");

            return new OleEntry
            {
                Name = Encoding.Unicode.GetString(raw.Slice(0, nameBytes - (nameBytes % 2))),
                IsStorage = raw[66] == 1,
                StartSector = BinaryPrimitives.ReadUInt32LittleEndian(raw.Slice(116)),
                Size = size
            };
        }

        private void ReadChildren(byte[] directory, uint parentIndex, OleEntry parent, HashSet<uint> visited, int depth)
        {
            if (depth > _MaxStorageDepth) throw new InvalidDataException("The OLE compound file has too many nested storages.");

            // Siblings form a binary tree; walk it without recursion because an untrusted tree can be a long list
            Stack<uint> pending = new Stack<uint>();
            pending.Push(ReadLink(directory, parentIndex, 76));

            while (pending.Count > 0)
            {
                uint index = pending.Pop();
                if (index == _NoStream) continue;
                if (((long)index + 1) * _DirectoryEntrySize > directory.Length || !visited.Add(index))
                    throw new InvalidDataException("The OLE compound file has an invalid directory.");

                OleEntry entry = ReadDirectoryEntry(directory, index);
                pending.Push(ReadLink(directory, index, 72));
                pending.Push(ReadLink(directory, index, 68));

                parent.Children.Add(entry);
                if (entry.IsStorage) ReadChildren(directory, index, entry, visited, depth + 1);
            }

            parent.Children.Sort((a, b) => String.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static uint ReadLink(byte[] directory, uint index, int offset)
        {
            return BinaryPrimitives.ReadUInt32LittleEndian(directory.AsSpan(((int)index * _DirectoryEntrySize) + offset));
        }

        private static uint[] ToUInt32Array(byte[] data)
        {
            uint[] result = new uint[data.Length / 4];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i * 4));
            }

            return result;
        }

        #endregion
    }
}
