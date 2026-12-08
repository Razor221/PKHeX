using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PKHeX.Core;

/// <summary>
/// Personal Table storing <see cref="PersonalInfo4HGEngine"/> for Pokémon Kindred Gold.
/// </summary>
public sealed class PersonalTable4HGEngine : IPersonalTable, IPersonalTable<PersonalInfo4HGEngine>
{
    public static readonly PersonalTable4HGEngine Instance = new();

    private readonly PersonalInfo4HGEngine[] Table;

    public ushort MaxSpeciesID => KindredGoldData.MaxSpeciesID;
    public int Count => Table.Length;

    private PersonalTable4HGEngine()
    {
        var raw = KindredGoldData.PersonalBinary;
        var ha = KindredGoldData.HiddenAbilitiesBinary;
        int count = raw.Length / PersonalInfo4HGEngine.SIZE;
        Table = new PersonalInfo4HGEngine[count];
        for (int i = 0; i < count; i++)
        {
            var slice = raw.AsMemory(i * PersonalInfo4HGEngine.SIZE, PersonalInfo4HGEngine.SIZE);
            ushort hidden = (i * 2) + 2 <= ha.Length ? ReadUInt16LittleEndian(ha.AsSpan(i * 2)) : (ushort)0;
            byte formCount = i < KindredGoldData.FormTableBaseLimit ? KindredGoldData.GetFormCount((ushort)i) : (byte)1;
            Table[i] = new PersonalInfo4HGEngine(slice, hidden, formCount);
        }
    }

    public PersonalInfo4HGEngine this[int index] => Table[(uint)index < Table.Length ? index : 0];
    public PersonalInfo4HGEngine this[ushort species, byte form] => Table[GetFormIndex(species, form)];
    public PersonalInfo4HGEngine GetFormEntry(ushort species, byte form) => Table[GetFormIndex(species, form)];

    public int GetFormIndex(ushort species, byte form) => KindredGoldData.GetFormPersonalIndex(species, form);

    public bool IsSpeciesInGame(ushort species) =>
        species is (>= 1 and <= 493) or (>= 544 and <= KindredGoldData.MaxSpeciesID);

    public bool IsPresentInGame(ushort species, byte form)
    {
        if (!IsSpeciesInGame(species))
            return false;
        if (form == 0)
            return true;
        return form < Table[species].FormCount;
    }

    PersonalInfo IPersonalTable.this[int index] => this[index];
    PersonalInfo IPersonalTable.this[ushort species, byte form] => this[species, form];
    PersonalInfo IPersonalTable.GetFormEntry(ushort species, byte form) => GetFormEntry(species, form);
}
