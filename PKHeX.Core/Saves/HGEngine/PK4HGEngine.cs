using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PKHeX.Core;

/// <summary>
/// Generation 4 <see cref="PK4"/> format extended for <c>hg-engine</c> / Pokémon Kindred Gold.
/// </summary>
public sealed class PK4HGEngine : PK4
{
    public override ReadOnlySpan<ushort> ExtraBytes =>
    [
        0x5E, // Unused
        0x63, // Unused ribbon bits (0x42..0x43 and 0x64..0x67 are used by hg-engine)
    ];

    public override PersonalInfo4HGEngine PersonalInfo => PersonalTable4HGEngine.Instance.GetFormEntry(Species, Form);

    public override ushort MaxSpeciesID => KindredGoldData.MaxSpeciesID;
    public override ushort MaxMoveID => KindredGoldData.MaxMoveID;
    public override int MaxItemID => KindredGoldData.MaxItemID;
    public override int MaxAbilityID => KindredGoldData.MaxAbilityID;
    public override int MaxStringLengthNickname => 12;

    public PK4HGEngine() { }
    public PK4HGEngine(Memory<byte> data) : base(DecryptIfEncryptedHGEngine(data), skipDecrypt: true) { }
    internal PK4HGEngine(Memory<byte> data, bool skipDecrypt) : base(data, skipDecrypt) { }

    private static Memory<byte> DecryptIfEncryptedHGEngine(Memory<byte> data)
    {
        var span = data.Span;
        if (span.Length >= PokeCrypto.SIZE_4STORED)
        {
            ushort stored = ReadUInt16LittleEndian(span[6..]);
            ushort calc = Checksums.Add16(span[8..PokeCrypto.SIZE_4STORED]);
            if (calc != stored)
                PokeCrypto.Decrypt45(span);
        }
        return data;
    }

    public override PK4HGEngine Clone() => new(Data.ToArray(), skipDecrypt: true);

    // EXP is 21 bits (0..0x1FFFFF); bit 31 stores Ability MSB (for abilities > 255).
    public override uint EXP
    {
        get => ReadUInt32LittleEndian(Data[0x10..]) & 0x001F_FFFFu;
        set => WriteUInt32LittleEndian(Data[0x10..], (ReadUInt32LittleEndian(Data[0x10..]) & 0xFFE0_0000u) | (value & 0x001F_FFFFu));
    }

    // 9-bit Ability: LSB at 0x15, bit 8 at bit 7 of 0x13 (bit 31 of u32@0x10).
    public override int Ability
    {
        get => Data[0x15] | ((Data[0x13] >> 7) << 8);
        set
        {
            Data[0x15] = (byte)(value & 0xFF);
            Data[0x13] = (byte)((Data[0x13] & 0x7F) | (((value >> 8) & 1) << 7));
        }
    }

    // 0x41: bits 0..5 = ShinyLeaf, bit 6 = HiddenAbility, bit 7 = CritHitEvoBit.
    public override int ShinyLeaf
    {
        get => Data[0x41] & 0x3F;
        set => Data[0x41] = (byte)((Data[0x41] & 0xC0) | (value & 0x3F));
    }

    public bool HiddenAbility
    {
        get => (Data[0x41] & 0x40) != 0;
        set => Data[0x41] = (byte)((Data[0x41] & ~0x40) | (value ? 0x40 : 0));
    }

    // 0x42..0x43 (MON_DATA_RESERVED_114): bit 0 = AbilitySlotSwapped, bits 1..5 = NatureOverride (0=none, 1..25=Nature+1).
    public bool AbilitySlotSwapped
    {
        get => (Data[0x42] & 0x01) != 0;
        set => Data[0x42] = (byte)((Data[0x42] & ~0x01) | (value ? 0x01 : 0));
    }

    public byte NatureOverride
    {
        get => (byte)((ReadUInt16LittleEndian(Data[0x42..]) & 0x003E) >> 1);
        set
        {
            ushort raw = ReadUInt16LittleEndian(Data[0x42..]);
            raw = (ushort)((raw & ~0x003E) | ((value & 0x1F) << 1));
            WriteUInt16LittleEndian(Data[0x42..], raw);
        }
    }

    public override Nature StatAlignment
    {
        get
        {
            var ovr = NatureOverride;
            return ovr is >= 1 and <= 25 ? (Nature)(ovr - 1) : Nature;
        }
        set
        {
            if (value == Nature || !value.IsFixed)
                NatureOverride = 0;
            else
                NatureOverride = (byte)((byte)value + 1);
        }
    }

    public override int AbilityNumber
    {
        get
        {
            if (HiddenAbility)
                return 4;
            int slot = AbilitySlotSwapped ? (PIDAbility ^ 1) : PIDAbility;
            return 1 << slot;
        }
        set { }
    }

    public override void RefreshAbility(int n)
    {
        var pi = PersonalInfo;
        if ((uint)n < pi.AbilityCount)
            Ability = pi.GetAbilityAtIndex(n);
        HiddenAbility = n == 2;
        AbilitySlotSwapped = n < 2 && n != PIDAbility;
    }

    // 12-Character Nickname Codec (ov_0129 @ 0x023DAD98 / 0x023DB430):
    // - 0x48..0x5D (u16[11]) holds chars 0..9 + 0xFFFF padding (0x5E unused, 0x5F Version untouched).
    // - 0x64..0x67 (u32) holds 0xA5000000 | ((c11 & 0xFFF) << 12) | (c10 & 0xFFF) when len >= 11 (0xFFF = unused 12th char).
    public override string Nickname
    {
        get
        {
            Span<byte> buf = stackalloc byte[26]; // up to 12 chars + terminator
            int count = 0;
            for (int i = 0; i < 10; i++)
            {
                ushort ch = ReadUInt16LittleEndian(Data[(0x48 + (i * 2))..]);
                if (ch is StringConverter4.Terminator or 0)
                    break;
                WriteUInt16LittleEndian(buf[(count * 2)..], ch);
                count++;
            }

            if (count == 10 && !IsEgg)
            {
                uint ext = ReadUInt32LittleEndian(Data[0x64..]);
                if ((ext >> 24) == 0xA5)
                {
                    ushort c10 = (ushort)(ext & 0xFFFu);
                    ushort c11 = (ushort)((ext >> 12) & 0xFFFu);
                    if (c10 != 0x0FFF)
                    {
                        WriteUInt16LittleEndian(buf[(count * 2)..], c10);
                        count++;
                        if (c11 != 0x0FFF)
                        {
                            WriteUInt16LittleEndian(buf[(count * 2)..], c11);
                            count++;
                        }
                    }
                }
            }

            return StringConverter4.GetString(buf[..(count * 2)]);
        }
        set
        {
            var language = Language;
            CheckKoreanNidoranDPPt(value, ref language);

            Span<byte> encoded = stackalloc byte[26];
            StringConverter4.SetString(encoded, value, 12, language, StringConverterOption.None);

            int len = 0;
            while (len < 12)
            {
                ushort ch = ReadUInt16LittleEndian(encoded[(len * 2)..]);
                if (ch is StringConverter4.Terminator or 0)
                    break;
                len++;
            }

            int baseCount = Math.Min(len, 10);
            for (int i = 0; i < baseCount; i++)
                WriteUInt16LittleEndian(Data[(0x48 + (i * 2))..], ReadUInt16LittleEndian(encoded[(i * 2)..]));
            for (int i = baseCount; i < 11; i++)
                WriteUInt16LittleEndian(Data[(0x48 + (i * 2))..], StringConverter4.Terminator);

            if (len >= 11)
            {
                ushort c10 = ReadUInt16LittleEndian(encoded[20..]);
                ushort c11 = len >= 12 ? ReadUInt16LittleEndian(encoded[22..]) : (ushort)0x0FFF;
                if (c10 <= 0x0FFE)
                {
                    if (c11 > 0x0FFE)
                        c11 = 0x0FFF;
                    WriteUInt32LittleEndian(Data[0x64..], 0xA500_0000u | ((uint)c11 << 12) | c10);
                }
                else if (Data[0x67] == 0xA5)
                {
                    WriteUInt32LittleEndian(Data[0x64..], 0u);
                }
            }
            else if (Data[0x67] == 0xA5)
            {
                WriteUInt32LittleEndian(Data[0x64..], 0u);
            }
        }
    }

    public override int GetMovePP(ushort move, int ppUpCount) => KindredGoldData.GetMoveBasePP(move) * (5 + ppUpCount) / 5;
}
