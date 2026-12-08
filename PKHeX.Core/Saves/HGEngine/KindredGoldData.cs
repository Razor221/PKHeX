using System;
using System.Collections.Generic;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PKHeX.Core;

/// <summary>
/// Embedded binary &amp; localized data tables extracted from Pokémon Kindred Gold (<c>hg-engine</c>).
/// </summary>
public static class KindredGoldData
{
    public const ushort MaxSpeciesID = 1075;
    public const int PersonalEntryCount = 1535;
    public const int PersonalEntrySize = 0x2C;
    public const ushort MaxMoveID = 922;
    public const int MaxItemID = 2684;
    public const int MaxAbilityID = 319;
    public const int FormTableBaseLimit = 1075;
    public const int FormSlotsPerSpecies = 32;
    public const int FormSpeciesOffset = 1076;

    private static readonly Lazy<DataStore> Store = new(LoadStore);

    public static string[] SpeciesNames => Store.Value.SpeciesNames;
    public static string[] MoveNames => Store.Value.MoveNames;
    public static string[] AbilityNames => Store.Value.AbilityNames;
    public static string[] ItemNames => Store.Value.ItemNames;
    public static byte[] PersonalBinary => Store.Value.PersonalBinary;
    public static byte[] HiddenAbilitiesBinary => Store.Value.HiddenAbilitiesBinary;
    public static byte[] FormDataBinary => Store.Value.FormDataBinary;
    public static byte[] FormBaseBinary => Store.Value.FormBaseBinary;
    public static byte[] MoveBasePP => Store.Value.MoveBasePP;
    public static byte[] ItemPockets => Store.Value.ItemPockets;
    public static ushort[] HeldItems => Store.Value.HeldItems;

    private sealed class DataStore
    {
        public required string[] SpeciesNames { get; init; }
        public required string[] MoveNames { get; init; }
        public required string[] AbilityNames { get; init; }
        public required string[] ItemNames { get; init; }
        public required byte[] PersonalBinary { get; init; }
        public required byte[] HiddenAbilitiesBinary { get; init; }
        public required byte[] FormDataBinary { get; init; }
        public required byte[] FormBaseBinary { get; init; }
        public required byte[] MoveBasePP { get; init; }
        public required byte[] ItemPockets { get; init; }
        public required ushort[] HeldItems { get; init; }
        public required Dictionary<string, ushort> SpeciesLookup { get; init; }
        public required Dictionary<string, ushort> MoveLookup { get; init; }
        public required Dictionary<string, int> AbilityLookup { get; init; }
        public required Dictionary<string, int> ItemLookup { get; init; }
    }

    private static DataStore LoadStore()
    {
        var species = Util.GetStringList("kg_species_en");
        var moves = Util.GetStringList("kg_moves_en");
        var abilities = Util.GetStringList("kg_abilities_en");
        var items = Util.GetStringList("kg_items_en");

        var personal = Util.GetBinaryResource("personal_kg.bin");
        var hidden = Util.GetBinaryResource("hidden_abilities_kg.bin");
        var formData = Util.GetBinaryResource("form_data_kg.bin");
        var formBase = Util.GetBinaryResource("form_base_kg.bin");
        var movePP = Util.GetBinaryResource("move_pp_kg.bin");
        var pockets = Util.GetBinaryResource("item_pockets_kg.bin");

        var held = new List<ushort>(pockets.Length) { 0 };
        for (ushort i = 1; i < pockets.Length && i < items.Length; i++)
        {
            if (pockets[i] == 7) // Key Items are not holdable
                continue;
            if (!IsValidItemName(items[i]))
                continue;
            held.Add(i);
        }

        var speciesMap = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
        for (ushort i = 1; i < species.Length && i <= MaxSpeciesID; i++)
        {
            if (i is >= 494 and <= 543)
                continue;
            var name = species[i];
            if (name.Length == 0 || name == "-----")
                continue;
            speciesMap.TryAdd(NormalizeName(name), i);
        }

        var moveMap = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
        for (ushort i = 1; i < moves.Length; i++)
        {
            var name = moves[i];
            if (name.Length == 0 || name == "-" || name.StartsWith("MOVE_", StringComparison.Ordinal))
                continue;
            moveMap.TryAdd(NormalizeName(name), i);
        }

        var abilityMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < abilities.Length; i++)
        {
            var name = abilities[i];
            if (name.Length == 0 || name is "-" or "Placeholder")
                continue;
            abilityMap.TryAdd(NormalizeName(name), i);
            abilityMap.TryAdd(NormalizeCompact(name), i);
        }

        var itemMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i < items.Length; i++)
        {
            var name = items[i];
            if (!IsValidItemName(name))
                continue;
            itemMap.TryAdd(NormalizeName(name), i);
        }

        return new DataStore
        {
            SpeciesNames = species,
            MoveNames = moves,
            AbilityNames = abilities,
            ItemNames = items,
            PersonalBinary = personal,
            HiddenAbilitiesBinary = hidden,
            FormDataBinary = formData,
            FormBaseBinary = formBase,
            MoveBasePP = movePP,
            ItemPockets = pockets,
            HeldItems = [.. held],
            SpeciesLookup = speciesMap,
            MoveLookup = moveMap,
            AbilityLookup = abilityMap,
            ItemLookup = itemMap,
        };
    }

    public static bool IsValidItemName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        if (name is "None" or "???" or "(None)" or "-")
            return false;
        if (name.StartsWith("[01CA]", StringComparison.Ordinal))
            return false;
        return true;
    }

    private static string NormalizeName(ReadOnlySpan<char> value)
    {
        var trimmed = value.Trim();
        if (!trimmed.Contains('’') && !trimmed.Contains('‘'))
            return trimmed.ToString();
        return trimmed.ToString().Replace('’', '\'').Replace('‘', '\'');
    }

    private static string NormalizeCompact(ReadOnlySpan<char> value)
    {
        Span<char> buf = stackalloc char[value.Length];
        int n = 0;
        foreach (var ch in value)
        {
            if (char.IsLetterOrDigit(ch))
                buf[n++] = char.ToUpperInvariant(ch);
        }
        return new string(buf[..n]);
    }

    /// <summary>
    /// Converts a Kindred Gold internal species ID (and optional form) to National Dex species + form.
    /// </summary>
    public static (ushort Species, byte Form) ToNationalSpecies(ushort internalSpecies, byte form = 0)
    {
        if (internalSpecies == 0)
            return (0, 0);
        if (internalSpecies <= 493)
            return (internalSpecies, form);
        if (internalSpecies is >= 544 and <= MaxSpeciesID)
            return ((ushort)(internalSpecies - 50), form);

        if (internalSpecies is >= FormSpeciesOffset and < PersonalEntryCount)
        {
            int idx = internalSpecies - FormSpeciesOffset;
            var formBase = FormBaseBinary;
            if ((idx * 2) + 2 <= formBase.Length)
            {
                ushort baseSpecies = ReadUInt16LittleEndian(formBase.AsSpan(idx * 2));
                byte foundForm = FindFormIndexForAdjusted(baseSpecies, internalSpecies);
                var (natBase, _) = ToNationalSpecies(baseSpecies, 0);
                return (natBase, foundForm);
            }
        }
        return (0, 0);
    }

    private static byte FindFormIndexForAdjusted(ushort baseSpecies, ushort adjustedSpecies)
    {
        if (baseSpecies >= FormTableBaseLimit)
            return 0;
        var data = FormDataBinary;
        int rowOffset = baseSpecies * FormSlotsPerSpecies * 2;
        for (int f = 0; f < FormSlotsPerSpecies; f++)
        {
            ushort val = (ushort)(ReadUInt16LittleEndian(data.AsSpan(rowOffset + (f * 2))) & 0x7FFF);
            if (val == adjustedSpecies)
                return (byte)(f + 1);
        }
        return 0;
    }

    /// <summary>
    /// Converts a National Dex species ID (1..1025) to Kindred Gold's internal species ID.
    /// </summary>
    public static ushort ToInternalSpecies(ushort natSpecies) => natSpecies switch
    {
        0 => 0,
        <= 493 => natSpecies,
        <= 1025 => (ushort)(natSpecies + 50),
        _ => 0,
    };

    /// <summary>
    /// Converts a standard PKHeX move ID to Kindred Gold's internal move ID.
    /// </summary>
    public static ushort ToInternalMove(ushort stdMove) => stdMove switch
    {
        0 => 0,
        <= 467 => stdMove,
        _ when stdMove + 3 <= MaxMoveID => (ushort)(stdMove + 3),
        _ => 0,
    };

    /// <summary>
    /// Converts Kindred Gold's internal move ID to standard PKHeX move ID.
    /// </summary>
    public static ushort ToStandardMove(ushort internalMove) => internalMove switch
    {
        0 => 0,
        <= 467 => internalMove,
        >= 471 and <= MaxMoveID => (ushort)(internalMove - 3),
        _ => 0,
    };

    public static int GetFormPersonalIndex(ushort baseSpecies, byte form)
    {
        if (form == 0)
            return baseSpecies < PersonalEntryCount ? baseSpecies : 0;
        if (baseSpecies < FormTableBaseLimit && form <= FormSlotsPerSpecies)
        {
            int offset = ((baseSpecies * FormSlotsPerSpecies) + (form - 1)) * 2;
            var data = FormDataBinary;
            if (offset + 2 <= data.Length)
            {
                ushort mapped = (ushort)(ReadUInt16LittleEndian(data.AsSpan(offset)) & 0x7FFF);
                if (mapped != 0 && mapped < PersonalEntryCount)
                    return mapped;
            }
        }
        return baseSpecies < PersonalEntryCount ? baseSpecies : 0;
    }

    public static byte GetFormCount(ushort baseSpecies)
    {
        if (baseSpecies >= FormTableBaseLimit)
            return 1;
        var data = FormDataBinary;
        int rowOffset = baseSpecies * FormSlotsPerSpecies * 2;
        int maxForm = 0;
        for (int f = 0; f < FormSlotsPerSpecies; f++)
        {
            ushort mapped = (ushort)(ReadUInt16LittleEndian(data.AsSpan(rowOffset + (f * 2))) & 0x7FFF);
            if (mapped != 0)
                maxForm = f + 1;
        }
        // Account for Gen 4 cosmetic/legacy forms that share base stats or sit in otherpoke (e.g. Unown/Burmy/Castform)
        if (maxForm > 0)
            return (byte)(maxForm + 1);

        var (nat, _) = ToNationalSpecies(baseSpecies, 0);
        if (nat != 0)
        {
            var fc = PersonalTable.ZA.GetFormEntry(nat, 0).FormCount;
            if (fc > 1)
                return fc;
        }
        return 1;
    }

    public static int GetMoveBasePP(ushort internalMove)
    {
        var pp = MoveBasePP;
        return internalMove < pp.Length ? pp[internalMove] : 0;
    }

    public static string GetSpeciesDisplayName(ushort internalSpecies)
    {
        var names = SpeciesNames;
        return internalSpecies < names.Length ? names[internalSpecies] : string.Empty;
    }

    public static bool TryGetSpeciesByName(ReadOnlySpan<char> name, out ushort internalSpecies)
        => Store.Value.SpeciesLookup.TryGetValue(NormalizeName(name), out internalSpecies);

    public static bool TryGetMoveByName(ReadOnlySpan<char> name, out ushort internalMove)
        => Store.Value.MoveLookup.TryGetValue(NormalizeName(name), out internalMove);

    public static bool TryGetAbilityByName(ReadOnlySpan<char> name, out int abilityId)
    {
        var map = Store.Value.AbilityLookup;
        if (map.TryGetValue(NormalizeName(name), out abilityId))
            return true;
        return map.TryGetValue(NormalizeCompact(name), out abilityId);
    }

    public static bool TryGetItemByName(ReadOnlySpan<char> name, out int itemId)
        => Store.Value.ItemLookup.TryGetValue(NormalizeName(name), out itemId);
}
