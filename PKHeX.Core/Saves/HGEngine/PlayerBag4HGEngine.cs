using System;
using System.Collections.Generic;
using static PKHeX.Core.InventoryType;

namespace PKHeX.Core;

/// <summary>
/// Bag inventory handler for <see cref="SAV4HGEngine"/> (<c>0x644</c>, size <c>0x98C</c>).
/// </summary>
public sealed class PlayerBag4HGEngine : PlayerBag
{
    public const int BaseOffset = 0x644;

    public override IReadOnlyList<InventoryPouch4> Pouches { get; } = GetPouches(ItemStorage4HGEngine.Instance);
    public override ItemStorage4HGEngine Info => ItemStorage4HGEngine.Instance;

    // Exact offsets and slot capacities verified against Bag_GetItemPocket (ov_0129 @ 0x023D8278)
    private static InventoryPouch4[] GetPouches(ItemStorage4HGEngine info) =>
    [
        new(0x000, 999, info, Items,       245),
        new(0x3D4, 001, info, KeyItems,     92),
        new(0x544, 099, info, TMHMs,       101),
        new(0x6D8, 999, info, MailItems,    12),
        new(0x708, 999, info, Medicine,     40),
        new(0x7A8, 999, info, Berries,      64),
        new(0x8A8, 999, info, Balls,        26),
        new(0x910, 999, info, BattleItems,  30),
    ];

    public PlayerBag4HGEngine(SAV4HGEngine sav) : this(sav.General[BaseOffset..]) { }
    public PlayerBag4HGEngine(ReadOnlySpan<byte> data) => Pouches.LoadAll(data);

    public override void CopyTo(SaveFile sav) => CopyTo((SAV4HGEngine)sav);
    public void CopyTo(SAV4HGEngine sav) => CopyTo(sav.General[BaseOffset..]);
    public void CopyTo(Span<byte> data) => Pouches.SaveAll(data);

    public override int GetMaxCount(InventoryType type, int itemIndex)
    {
        if (type is TMHMs && ItemConverter.IsItemHM4((ushort)itemIndex))
            return 1;
        return GetMaxCount(type);
    }
}
