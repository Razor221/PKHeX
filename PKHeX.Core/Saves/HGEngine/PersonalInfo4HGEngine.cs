using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PKHeX.Core;

/// <summary>
/// <see cref="PersonalInfo"/> class for <c>hg-engine</c> / Pokémon Kindred Gold (<c>a/0/0/2</c> + <c>a/0/2/8[7]</c>).
/// </summary>
public sealed class PersonalInfo4HGEngine(Memory<byte> raw, ushort hiddenAbility, byte formCount)
    : PersonalInfo, IPersonalAbility12H
{
    public const int SIZE = KindredGoldData.PersonalEntrySize; // 0x2C

    private Span<byte> Data => raw.Span;
    public override byte[] Write() => raw.ToArray();

    public override int HP { get => Data[0x00]; set => Data[0x00] = (byte)value; }
    public override int ATK { get => Data[0x01]; set => Data[0x01] = (byte)value; }
    public override int DEF { get => Data[0x02]; set => Data[0x02] = (byte)value; }
    public override int SPE { get => Data[0x03]; set => Data[0x03] = (byte)value; }
    public override int SPA { get => Data[0x04]; set => Data[0x04] = (byte)value; }
    public override int SPD { get => Data[0x05]; set => Data[0x05] = (byte)value; }
    public override byte Type1 { get => Data[0x06]; set => Data[0x06] = value; }
    public override byte Type2 { get => Data[0x07]; set => Data[0x07] = value; }
    public override byte CatchRate { get => Data[0x08]; set => Data[0x08] = value; }
    public override int BaseEXP { get => Data[0x09]; set => Data[0x09] = (byte)value; }

    private int EVYield
    {
        get => ReadUInt16LittleEndian(Data[0x0A..]);
        set => WriteUInt16LittleEndian(Data[0x0A..], (ushort)value);
    }

    public override int EV_HP  { get => (EVYield >> 0) & 0x3;  set => EVYield = (EVYield & ~(0x3 << 0)) | ((value & 0x3) << 0); }
    public override int EV_ATK { get => (EVYield >> 2) & 0x3;  set => EVYield = (EVYield & ~(0x3 << 2)) | ((value & 0x3) << 2); }
    public override int EV_DEF { get => (EVYield >> 4) & 0x3;  set => EVYield = (EVYield & ~(0x3 << 4)) | ((value & 0x3) << 4); }
    public override int EV_SPE { get => (EVYield >> 6) & 0x3;  set => EVYield = (EVYield & ~(0x3 << 6)) | ((value & 0x3) << 6); }
    public override int EV_SPA { get => (EVYield >> 8) & 0x3;  set => EVYield = (EVYield & ~(0x3 << 8)) | ((value & 0x3) << 8); }
    public override int EV_SPD { get => (EVYield >> 10) & 0x3; set => EVYield = (EVYield & ~(0x3 << 10)) | ((value & 0x3) << 10); }

    public int Item1 { get => ReadInt16LittleEndian(Data[0x0C..]); set => WriteInt16LittleEndian(Data[0x0C..], (short)value); }
    public int Item2 { get => ReadInt16LittleEndian(Data[0x0E..]); set => WriteInt16LittleEndian(Data[0x0E..], (short)value); }
    public override byte Gender { get => Data[0x10]; set => Data[0x10] = value; }
    public override byte HatchCycles { get => Data[0x11]; set => Data[0x11] = value; }
    public override byte BaseFriendship { get => Data[0x12]; set => Data[0x12] = value; }
    public override byte EXPGrowth { get => Data[0x13]; set => Data[0x13] = value; }
    public override int EggGroup1 { get => Data[0x14]; set => Data[0x14] = (byte)value; }
    public override int EggGroup2 { get => Data[0x15]; set => Data[0x15] = (byte)value; }

    // 16-bit abilities in hg-engine mondata.narc: 0x16..0x17 (Ability1), 0x1A..0x1B (Ability2)
    public int Ability1 { get => ReadUInt16LittleEndian(Data[0x16..]); set => WriteUInt16LittleEndian(Data[0x16..], (ushort)value); }
    public override int EscapeRate { get => Data[0x18]; set => Data[0x18] = (byte)value; }
    public override int Color { get => Data[0x19] & 0x7F; set => Data[0x19] = (byte)((Data[0x19] & 0x80) | (value & 0x7F)); }
    public int Ability2 { get => ReadUInt16LittleEndian(Data[0x1A..]); set => WriteUInt16LittleEndian(Data[0x1A..], (ushort)value); }
    public int AbilityH { get; set; } = hiddenAbility;

    public override byte FormCount { get; set; } = formCount;

    public override int AbilityCount => 3;

    public bool IsAbility12Same => Ability2 == 0 || Ability1 == Ability2;

    public override int GetIndexOfAbility(int abilityID)
    {
        if (abilityID == Ability1)
            return 0;
        if (Ability2 != 0 && abilityID == Ability2)
            return 1;
        if (AbilityH != 0 && abilityID == AbilityH)
            return 2;
        return -1;
    }

    public override int GetAbilityAtIndex(int abilityIndex) => abilityIndex switch
    {
        0 => Ability1,
        1 => Ability2 != 0 ? Ability2 : Ability1,
        2 => AbilityH != 0 ? AbilityH : Ability1,
        _ => throw new ArgumentOutOfRangeException(nameof(abilityIndex), abilityIndex, null),
    };
}
