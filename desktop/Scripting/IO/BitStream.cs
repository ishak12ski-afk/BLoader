// Wire format adapted from Bunny Loader's BitReader and BitWriter.
using System;
using System.Collections.Generic;
using System.IO;

namespace Terraria.ModLoader.IO
{
    public class BitWriter
    {
        private readonly List<byte> bytes = new List<byte>();
        private byte partial;
        private int bitIndex;

        public void WriteBit(bool bit)
        {
            if (bit) partial |= (byte)(1 << bitIndex);
            if (++bitIndex == 8)
            {
                bytes.Add(partial);
                partial = 0;
                bitIndex = 0;
            }
        }

        public void Flush(BinaryWriter writer)
        {
            int count = checked(bytes.Count * 8 + bitIndex);
            while (count >= 128)
            {
                writer.Write((byte)((count & 127) | 128));
                count >>= 7;
            }
            writer.Write((byte)count);
            foreach (byte value in bytes) writer.Write(value);
            if (bitIndex != 0) writer.Write(partial);
        }
    }

    public class BitReader
    {
        private readonly byte[] bytes;
        public int MaxBits { get; private set; }
        public int BitsRead { get; private set; }

        public BitReader(BinaryReader reader)
        {
            MaxBits = ReadCount(reader);
            int byteCount = MaxBits / 8 + (MaxBits % 8 == 0 ? 0 : 1);
            bytes = reader.ReadBytes(byteCount);
            if (bytes.Length != byteCount) throw new EndOfStreamException();
        }

        public bool ReadBit()
        {
            if (BitsRead >= MaxBits) throw new IOException("Read overflow while reading compressed bits");
            int bit = BitsRead++;
            return (bytes[bit / 8] & (1 << (bit % 8))) != 0;
        }

        private static int ReadCount(BinaryReader reader)
        {
            int value = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte bits = reader.ReadByte();
                if (shift == 28 && bits > 7) throw new FormatException("Invalid bit count.");
                value |= (bits & 127) << shift;
                if ((bits & 128) == 0) return value;
            }
            throw new FormatException("Invalid bit count.");
        }
    }
}
