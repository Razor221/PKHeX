using System;
using System.Collections.Generic;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PKHeX.Core;

/// <summary>
/// <see cref="SaveFile"/> format for Pokémon Kindred Gold (<c>hg-engine</c>, <see cref="GameVersion.HGSS"/> base).
/// </summary>
public sealed class SAV4HGEngine : SAV4, IBoxDetailName, IBoxDetailWallpaper
{
    public const int GeneralSize = 0xFFA0;
    public const int StorageSize = 0x1E4FC;
    public const int StorageStart = 0x10000;

    private const int BOX_COUNT = 30;
    private const int BOX_NAME_LEN = 40;
    private const int BOX_DATA_LEN = 0x1000;
    private const int BOX_END = BOX_COUNT * BOX_DATA_LEN; // 0x1E000
    private const int BOX_NAME = 0x1E008;
    private const int BOX_WP = BOX_NAME + (BOX_COUNT * BOX_NAME_LEN); // 0x1E4B8
    private const int BOX_FLAGS = BOX_WP + BOX_COUNT; // 0x1E4D6
    private const int FlagsBoxContentChangedAll = 0x3FFF_FFFF; // 30 boxes

    // Detached backing buffers for unmapped/shifted Gen 4 sub-blocks so Kindred Gold's expanded General blocks are never clobbered.
    private readonly Memory<byte> DetachedMystery = new byte[MysteryBlock4HGSS.Size];
    private readonly Memory<byte> DetachedDex = new byte[0x400];
    private readonly Memory<byte> DetachedRival = new byte[14];
    private bool _boxesModified;

    public SAV4HGEngine() : base(GeneralSize, StorageSize)
    {
        Initialize();
        Version = GameVersion.HG;
        Magic = MAGIC_JAPAN_INTL;
        Mystery = new MysteryBlock4HGEngine(this, DetachedMystery);
        Dex = new Zukan4(this, DetachedDex);
    }

    public SAV4HGEngine(Memory<byte> data) : base(data, GeneralSize, StorageSize, StorageStart)
    {
        Initialize();
        Mystery = new MysteryBlock4HGEngine(this, DetachedMystery);
        Dex = new Zukan4(this, DetachedDex);
    }

    private void Initialize()
    {
        AdventureInfo = 0;
        Trainer1 = 0x64;
        Party = 0x98;
        Box = 0;
    }

    public override Zukan4 Dex { get; }
    public override MysteryBlock4 Mystery { get; }
    public override bool HasPokeDex => false;
    protected override void SetDex(PKM pk) { }
    public override bool GetCaught(ushort species) => false;
    public override bool GetSeen(ushort species) => false;

    protected override SAV4 CloneInternal4() => State.Exportable ? new SAV4HGEngine(Data.ToArray()) : new SAV4HGEngine();

    public override GameVersion Version { get => (GameVersion)ROMCode; set => ROMCode = (byte)value; }
    public override PersonalTable4HGEngine Personal => PersonalTable4HGEngine.Instance;
    public override ReadOnlySpan<ushort> HeldItems => KindredGoldData.HeldItems;
    public override PlayerBag4HGEngine Inventory => new(this);

    private static readonly string[] HGEngineExtensions = ["pk4hgengine", .. EntityFileExtension.GetExtensionsAtOrBelow(4)];
    public override IReadOnlyList<string> PKMExtensions => HGEngineExtensions;

    public override PK4HGEngine BlankPKM => new();
    public override Type PKMType => typeof(PK4HGEngine);
    protected override PK4HGEngine GetPKM(Memory<byte> data) => new(data, skipDecrypt: true);

    public override int BoxCount => BOX_COUNT;
    public override int MaxStringLengthNickname => 12;
    public override ushort MaxSpeciesID => KindredGoldData.MaxSpeciesID;
    public override ushort MaxMoveID => KindredGoldData.MaxMoveID;
    public override int MaxItemID => KindredGoldData.MaxItemID;
    public override int MaxAbilityID => KindredGoldData.MaxAbilityID;

    protected override int FooterSize => 0x10;
    protected override BlockInfo4[] ExtraBlocks => [];

    // Preserve shifted/expanded sub-blocks untouched; avoid calling base SetBox/SetChecksums mutations on zero-edit export.
    protected override int EventWork => 0;
    protected override int EventFlag => 0;
    protected override int DaycareOffset => 0;

    public override BattleFrontierFacility4 MaxFacility => BattleFrontierFacility4.Arcade;
    public override int M { get => 0; set { } }
    public override int X { get => 0; set { } }
    public override int Y { get => 0; set { } }
    public override int X2 { get => 0; set { } }
    public override int Y2 { get => 0; set { } }
    public override int Z { get => 0; set { } }
    public override uint SwarmSeed { get => 0; set { } }
    public override uint SwarmMaxCountModulo => 20;
    public override int BP { get => 0; set { } }
    public override uint BattleTowerSeed { get => 0; set { } }
    public override Span<byte> RivalNameTrash { get => DetachedRival.Span; set { } }

    public int Badges16
    {
        get => General[Trainer1 + 0x1F];
        set => General[Trainer1 + 0x1F] = (byte)value;
    }

    protected override Memory<byte> GetFinalData()
    {
        if (_boxesModified)
            FlagsBoxContentChanged = FlagsBoxContentChangedAll;
        return base.GetFinalData();
    }

    protected override void WriteSlotBox(PKM pk, Span<byte> data, bool raw = false)
    {
        base.WriteSlotBox(pk, data, raw);
        _boxesModified = true;
    }

    protected override EntityWriteChanges ConditionForSlot(PKM pk, bool isParty)
    {
        var changes = base.ConditionForSlot(pk, isParty);
        if (!isParty && pk is PK4 { WalkingMood: not 0 } pk4)
        {
            pk4.WalkingMood = 0;
            changes |= EntityWriteChanges.FormOrMoodReset;
        }
        return changes;
    }

    #region Storage
    public override int GetBoxOffset(int box) => box * BOX_DATA_LEN;
    private static int GetBoxNameOffset(int box) => BOX_NAME + (box * BOX_NAME_LEN);
    private static int GetBoxWallpaperOffset(int box) => BOX_WP + box;

    public override int CurrentBox
    {
        get => Storage[BOX_END];
        set => Storage[BOX_END] = (byte)value;
    }

    public override byte[] BoxFlags
    {
        get => [Storage[BOX_FLAGS]];
        set => Storage[BOX_FLAGS] = value[0];
    }

    public int FlagsBoxContentChanged
    {
        get => ReadInt32LittleEndian(Storage[(BOX_END + 4)..]);
        set => WriteInt32LittleEndian(Storage[(BOX_END + 4)..], value);
    }

    private Span<byte> GetBoxNameSpan(int box) => Storage.Slice(GetBoxNameOffset(box), BOX_NAME_LEN);
    public string GetBoxName(int box) => GetString(GetBoxNameSpan(box));

    public void SetBoxName(int box, ReadOnlySpan<char> value)
    {
        const int maxlen = 8;
        var span = GetBoxNameSpan(box);
        SetString(span, value, maxlen, StringConverterOption.ClearZero);
        _boxesModified = true;
    }

    private static int AdjustWallpaper(int value, int shift) => value >= 0x10 ? value + shift : value;

    public int GetBoxWallpaper(int box) => AdjustWallpaper(Storage[GetBoxWallpaperOffset(box)], -0x10);

    public void SetBoxWallpaper(int box, int value)
    {
        Storage[GetBoxWallpaperOffset(box)] = (byte)AdjustWallpaper(value, 0x10);
        _boxesModified = true;
    }
    #endregion
}

internal sealed class MysteryBlock4HGEngine(SAV4HGEngine sav, Memory<byte> raw) : MysteryBlock4(sav, raw)
{
    protected override int CardStart => FlagStart + FlagRegionSize;
}
