using System;
using System.Collections.Generic;

namespace PKHeX.Core;

/// <summary>
/// Item storage definition for Pokémon Kindred Gold (<c>a/0/1/7</c>).
/// </summary>
public sealed class ItemStorage4HGEngine : IItemStorage
{
    public static readonly ItemStorage4HGEngine Instance = new();

    private readonly ushort[] Items;
    private readonly ushort[] Medicine;
    private readonly ushort[] Balls;
    private readonly ushort[] TMHMs;
    private readonly ushort[] Berries;
    private readonly ushort[] MailItems;
    private readonly ushort[] BattleItems;
    private readonly ushort[] KeyItems;

    private ItemStorage4HGEngine()
    {
        var pockets = KindredGoldData.ItemPockets;
        var names = KindredGoldData.ItemNames;
        var lists = new List<ushort>[8];
        for (int p = 0; p < 8; p++)
            lists[p] = new List<ushort>(64);

        for (ushort i = 1; i < pockets.Length && i < names.Length; i++)
        {
            if (!KindredGoldData.IsValidItemName(names[i]))
                continue;
            byte pocket = pockets[i];
            if (pocket < 8)
                lists[pocket].Add(i);
        }

        Items = [.. lists[0]];
        Medicine = [.. lists[1]];
        Balls = [.. lists[2]];
        TMHMs = [.. lists[3]];
        Berries = [.. lists[4]];
        MailItems = [.. lists[5]];
        BattleItems = [.. lists[6]];
        KeyItems = [.. lists[7]];
    }

    public bool IsLegal(InventoryType type, int itemIndex, int itemCount) => (uint)itemIndex <= KindredGoldData.MaxItemID;

    public ReadOnlySpan<ushort> GetItems(InventoryType type) => type switch
    {
        InventoryType.Items => Items,
        InventoryType.Medicine => Medicine,
        InventoryType.Balls => Balls,
        InventoryType.TMHMs => TMHMs,
        InventoryType.Berries => Berries,
        InventoryType.MailItems => MailItems,
        InventoryType.BattleItems => BattleItems,
        InventoryType.KeyItems => KeyItems,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}
