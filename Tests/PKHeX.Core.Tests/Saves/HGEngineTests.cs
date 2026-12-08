using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PKHeX.Core.Tests.Saves;

public static class HGEngineTests
{
    private static bool TryGetKindredSrmPath([NotNullWhen(true)] out string? path)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "kindred_reference", "KindredGold.srm");
            if (File.Exists(candidate))
            {
                path = candidate;
                return true;
            }
            dir = dir.Parent;
        }
        path = null;
        return false;
    }

    private static SAV4HGEngine CreateSyntheticSave()
    {
        var raw = new byte[SaveUtil.SIZE_G4RAW];
        WriteBlockFooter(raw.AsSpan(0, SAV4HGEngine.GeneralSize), saveCount: 1, blockId: 0);
        WriteBlockFooter(raw.AsSpan(SAV4HGEngine.StorageStart, SAV4HGEngine.StorageSize), saveCount: 1, blockId: 1);

        SaveUtil.TryGetSaveFile(raw, out var sav).Should().BeTrue();
        var kg = sav.Should().BeOfType<SAV4HGEngine>().Subject;
        kg.ChecksumsValid.Should().BeTrue();
        kg.Version = GameVersion.HG;
        kg.OT = "Aytac";
        kg.TID16 = 45374;
        kg.SID16 = 15759;

        var initialized = kg.Write().ToArray();
        SaveUtil.TryGetSaveFile(initialized, out var reloaded).Should().BeTrue();
        return reloaded.Should().BeOfType<SAV4HGEngine>().Subject;

        static void WriteBlockFooter(Span<byte> block, uint saveCount, ushort blockId)
        {
            WriteUInt32LittleEndian(block[^0x10..], saveCount);
            WriteUInt32LittleEndian(block[^0x0C..], (uint)block.Length);
            WriteUInt32LittleEndian(block[^0x08..], SAV4.MAGIC_JAPAN_INTL);
            WriteUInt16LittleEndian(block[^0x04..], blockId);
            WriteUInt16LittleEndian(block[^0x02..], Checksums.CRC16_CCITT(block[..^0x10]));
        }
    }

    [Fact]
    public static void KindredGold_ZeroMutationRoundTrip()
    {
        if (!TryGetKindredSrmPath(out var srmPath))
        {
            var synthetic = CreateSyntheticSave();
            synthetic.ChecksumsValid.Should().BeTrue();
            synthetic.BoxCount.Should().Be(30);
            var baseline = synthetic.Write().ToArray();
            SaveUtil.TryGetSaveFile(baseline, out var synReloaded).Should().BeTrue();
            var synKg = synReloaded.Should().BeOfType<SAV4HGEngine>().Subject;
            synKg.ChecksumsValid.Should().BeTrue();
            synKg.Write().ToArray().Should().Equal(baseline);
            return;
        }

        var bytes = File.ReadAllBytes(srmPath);
        SaveUtil.TryGetSaveFile(bytes, out var sav).Should().BeTrue();
        var kg = sav.Should().BeOfType<SAV4HGEngine>().Subject;

        kg.ChecksumsValid.Should().BeTrue();
        kg.OT.Should().Be("Aytac");
        kg.TID16.Should().Be(45374);
        kg.SID16.Should().Be(15759);
        kg.Money.Should().Be(3000u);
        kg.BoxCount.Should().Be(30);
        kg.PartyCount.Should().Be(3);

        // Verify all 6 existing Pokémon decrypt cleanly
        var p0 = kg.GetPartySlotAtIndex(0).Should().BeOfType<PK4HGEngine>().Subject;
        p0.Species.Should().Be(155); // Cyndaquil
        p0.Nickname.Should().Be("ABCDEFGHIJKL"); // 12-char nickname
        p0.OriginalTrainerName.Should().Be("Aytac");
        p0.Move1.Should().Be(33);
        p0.Move2.Should().Be(43);
        p0.Move3.Should().Be(108);
        p0.Stat_Level.Should().Be(6);

        var p1 = kg.GetPartySlotAtIndex(1).Should().BeOfType<PK4HGEngine>().Subject;
        p1.Species.Should().Be(974); // Tandemaus
        p1.Nickname.Should().Be("TANDEMAUS");
        p1.Move1.Should().Be(1);
        p1.Move2.Should().Be(611);

        var p2 = kg.GetPartySlotAtIndex(2).Should().BeOfType<PK4HGEngine>().Subject;
        p2.Species.Should().Be(161); // Sentret
        p2.Nickname.Should().Be("SENTRET");

        var b00 = kg.GetBoxSlotAtIndex(0, 0).Should().BeOfType<PK4HGEngine>().Subject;
        b00.Species.Should().Be(554); // Patrat
        b00.Nickname.Should().Be("PATRAT");

        var b01 = kg.GetBoxSlotAtIndex(0, 1).Should().BeOfType<PK4HGEngine>().Subject;
        b01.Species.Should().Be(396); // Starly
        b01.Nickname.Should().Be("STARLY");

        var b10 = kg.GetBoxSlotAtIndex(1, 0).Should().BeOfType<PK4HGEngine>().Subject;
        b10.Species.Should().Be(711); // Fletchling
        b10.Nickname.Should().Be("FLETCHLING");

        // Verify Bag Medicine slot 0 contains 5 Potions
        var bag = kg.Inventory;
        var medPouch = bag.Pouches.First(p => p.Type == InventoryType.Medicine);
        medPouch.Items[0].Index.Should().Be(17);
        medPouch.Items[0].Count.Should().Be(5);

        // Zero-mutation export must be byte-identical with valid CRCs
        var exported = kg.Write().ToArray();
        exported.Should().Equal(bytes);

        SaveUtil.TryGetSaveFile(exported, out var reloaded).Should().BeTrue();
        reloaded.Should().BeOfType<SAV4HGEngine>().Which.ChecksumsValid.Should().BeTrue();
    }

    [Fact]
    public static void KindredGold_ShowdownAnd12CharNicknameRoundTrip()
    {
        var kg = CreateSyntheticSave();

        const string weavileTxt = """
            ShadowClaw12 (Weavile) @ Heavy-Duty Boots
            Ability: Pickpocket
            Jolly Nature
            EVs: 252 Atk / 4 SpD / 252 Spe
            - Triple Axel
            - Ice Spinner
            - Knock Off
            - Swords Dance
            """;

        const string garchompTxt = """
            LandShark123 (Garchomp) @ Loaded Dice
            Ability: Rough Skin
            Jolly Nature
            EVs: 252 Atk / 4 SpD / 252 Spe
            - Scale Shot
            - Earthquake
            - Swords Dance
            - Fire Fang
            """;

        const string gardevoirTxt = """
            Gardevoir @ Gardevoirite
            Ability: Trace
            Timid Nature
            EVs: 252 SpA / 4 SpD / 252 Spe
            - Hyper Voice
            - Psyshock
            - Calm Mind
            - Focus Blast
            """;

        const string pecharuntTxt = """
            Pecharunt11 (Pecharunt) @ Skarmorite
            Ability: Poison Puppeteer
            Timid Nature
            EVs: 252 SpA / 4 SpD / 252 Spe
            - Malignant Chain
            - Shadow Ball
            - Nasty Plot
            - Recover
            """;

        var weavile = kg.BlankPKM;
        var weavileSet = new ShowdownSet(weavileTxt);
        weavileSet.InvalidLines.Should().BeEmpty();
        weavile.ApplySetDetails(weavileSet);
        weavile.Species.Should().Be(461);
        weavile.HeldItem.Should().Be(1120);
        weavile.Move1.Should().Be(816); // Triple Axel
        weavile.Move2.Should().Be(864); // Ice Spinner
        weavile.Ability.Should().Be(124); // Pickpocket
        weavile.HiddenAbility.Should().BeTrue();
        weavile.Nickname.Should().Be("ShadowClaw12");
        weavile.Version.Should().Be(GameVersion.HG);

        var garchomp = kg.BlankPKM;
        var garchompSet = new ShowdownSet(garchompTxt);
        garchompSet.InvalidLines.Should().BeEmpty();
        garchomp.ApplySetDetails(garchompSet);
        garchomp.Species.Should().Be(445);
        garchomp.HeldItem.Should().Be(1886);
        garchomp.Move1.Should().Be(802); // Scale Shot
        garchomp.Ability.Should().Be(24); // Rough Skin
        garchomp.HiddenAbility.Should().BeTrue();
        garchomp.Nickname.Should().Be("LandShark123");

        var gardevoir = kg.BlankPKM;
        var gardevoirSet = new ShowdownSet(gardevoirTxt);
        gardevoirSet.InvalidLines.Should().BeEmpty();
        gardevoir.ApplySetDetails(gardevoirSet);
        gardevoir.Species.Should().Be(282);
        gardevoir.HeldItem.Should().Be(657); // Gardevoirite
        gardevoir.Move1.Should().Be(304); // Hyper Voice
        gardevoir.Move2.Should().Be(476); // Psyshock (473 + 3)

        var pecharunt = kg.BlankPKM;
        var pecharuntSet = new ShowdownSet(pecharuntTxt);
        pecharuntSet.InvalidLines.Should().BeEmpty();
        pecharunt.ApplySetDetails(pecharuntSet);
        pecharunt.Species.Should().Be(1075); // 1025 + 50
        pecharunt.HeldItem.Should().Be(2565); // Skarmorite
        pecharunt.Ability.Should().Be(310); // Poison Puppeteer (>255!)
        (pecharunt.Data[0x13] >> 7).Should().Be(1);
        pecharunt.EXP.Should().Be(Experience.GetEXP(100, pecharunt.PersonalInfo.EXPGrowth));
        pecharunt.Move1.Should().Be(922); // Malignant Chain (919 + 3)
        pecharunt.Nickname.Should().Be("Pecharunt11");

        // Verify LegalityAnalysis does not throw or reject valid Kindred Gold Pokémon
        var la = new LegalityAnalysis(pecharunt);
        la.Parsed.Should().BeTrue();
        la.Valid.Should().BeTrue();

        // Verify Showdown export preserves English names across Gen 1-9 + Legends: Z-A
        var weavileExport = ShowdownParsing.GetShowdownText(weavile);
        weavileExport.Should().Contain("ShadowClaw12 (Weavile) (F) @ Heavy-Duty Boots");
        weavileExport.Should().Contain("Ability: Pickpocket");
        weavileExport.Should().Contain("- Triple Axel");
        weavileExport.Should().Contain("- Ice Spinner");

        var pecharuntExport = ShowdownParsing.GetShowdownText(pecharunt);
        pecharuntExport.Should().Contain("Pecharunt11 (Pecharunt) @ Skarmorite");
        pecharuntExport.Should().Contain("Ability: Poison Puppeteer");
        pecharuntExport.Should().Contain("- Malignant Chain");

        // Write to Party[0], Box[0,0], Box[1,0] (checks 0x1000 box stride!)
        kg.SetPartySlotAtIndex(weavile, 0);
        kg.SetBoxSlotAtIndex(garchomp, 0, 0);
        kg.SetBoxSlotAtIndex(pecharunt, 1, 0);

        var exported = kg.Write().ToArray();
        SaveUtil.TryGetSaveFile(exported, out var reloadedObj).Should().BeTrue();
        var reloaded = reloadedObj.Should().BeOfType<SAV4HGEngine>().Subject;
        reloaded.ChecksumsValid.Should().BeTrue();
        reloaded.FlagsBoxContentChanged.Should().Be(0x3FFF_FFFF);

        var rWeavile = reloaded.GetPartySlotAtIndex(0).Should().BeOfType<PK4HGEngine>().Subject;
        rWeavile.Nickname.Should().Be("ShadowClaw12");
        rWeavile.Version.Should().Be(GameVersion.HG);
        rWeavile.HeldItem.Should().Be(1120);
        rWeavile.Move1.Should().Be(816);
        rWeavile.Move2.Should().Be(864);
        rWeavile.Ability.Should().Be(124);
        rWeavile.HiddenAbility.Should().BeTrue();
        rWeavile.Nature.Should().Be(Nature.Jolly);
        rWeavile.EV_ATK.Should().Be(252);
        rWeavile.EV_SPE.Should().Be(252);
        var expectedStats = rWeavile.GetStats(rWeavile.PersonalInfo);
        rWeavile.Stat_HPMax.Should().Be(expectedStats[0]);
        rWeavile.Stat_ATK.Should().Be(expectedStats[1]);
        rWeavile.Stat_DEF.Should().Be(expectedStats[2]);
        rWeavile.Stat_SPE.Should().Be(expectedStats[3]);
        rWeavile.Stat_SPA.Should().Be(expectedStats[4]);
        rWeavile.Stat_SPD.Should().Be(expectedStats[5]);

        var rGarchomp = reloaded.GetBoxSlotAtIndex(0, 0).Should().BeOfType<PK4HGEngine>().Subject;
        rGarchomp.Nickname.Should().Be("LandShark123");
        rGarchomp.HeldItem.Should().Be(1886);
        rGarchomp.Move1.Should().Be(802);
        rGarchomp.Ability.Should().Be(24);
        rGarchomp.HiddenAbility.Should().BeTrue();

        var rPecharunt = reloaded.GetBoxSlotAtIndex(1, 0).Should().BeOfType<PK4HGEngine>().Subject;
        rPecharunt.Species.Should().Be(1075);
        rPecharunt.HeldItem.Should().Be(2565);
        rPecharunt.Ability.Should().Be(310);
        rPecharunt.Move1.Should().Be(922);
        rPecharunt.Nickname.Should().Be("Pecharunt11");

        // Shortening nickname <= 10 chars clears 0xA5 extension at 0x64..0x67
        rWeavile.Nickname = "Short";
        rWeavile.Nickname.Should().Be("Short");
        rWeavile.Data[0x67].Should().Be(0);
    }

    private sealed class TestEntitySummary(PKM pk, GameStrings strings) : EntitySummary(pk, strings);

    [Fact]
    public static void KindredGold_DragDropFileRoundTripAndSummary()
    {
        var kg = CreateSyntheticSave();
        kg.PKMExtensions.Should().Contain("pk4hgengine");

        var cyndaquil = new PK4HGEngine
        {
            Species = 155,
            Language = (int)LanguageID.English,
            Nickname = "ABCDEFGHIJKL",
            IsNicknamed = true,
            OriginalTrainerName = "Aytac",
            Version = GameVersion.HG,
            TID16 = kg.TID16,
            SID16 = kg.SID16,
            Move1 = 33,
            Move2 = 43,
            CurrentLevel = 6,
        };
        cyndaquil.ResetPartyStats();
        cyndaquil.RefreshChecksum();

        var tandemaus = new PK4HGEngine
        {
            Species = 974,
            Language = (int)LanguageID.English,
            Nickname = "TANDEMAUS",
            OriginalTrainerName = "Aytac",
            Version = GameVersion.HG,
            TID16 = kg.TID16,
            SID16 = kg.SID16,
            Ability = 53,
            Move1 = 1,
            Move2 = 611,
            CurrentLevel = 5,
        };
        tandemaus.ResetPartyStats();
        tandemaus.RefreshChecksum();

        // 1. Simulate drag-drop temp file creation & reload (236B decrypted/encrypted + 136B stored)
        foreach (var mon in new[] { cyndaquil, tandemaus })
        {
            var decParty = new byte[mon.SIZE_PARTY];
            mon.WriteDecryptedDataParty(decParty);

            var objWithSav = FileUtil.GetSupportedFile(decParty, $".{mon.Extension}", kg);
            var loadedWithSav = objWithSav.Should().BeOfType<PK4HGEngine>().Subject;
            loadedWithSav.Species.Should().Be(mon.Species);
            loadedWithSav.Nickname.Should().Be(mon.Nickname);
            loadedWithSav.Move1.Should().Be(mon.Move1);
            loadedWithSav.Move2.Should().Be(mon.Move2);
            loadedWithSav.Stat_Level.Should().Be(mon.Stat_Level);

            var objNoSav = FileUtil.GetSupportedFile(decParty, $".{mon.Extension}", null);
            var loadedNoSav = objNoSav.Should().BeOfType<PK4HGEngine>().Subject;
            loadedNoSav.Nickname.Should().Be(mon.Nickname);
            loadedNoSav.Species.Should().Be(mon.Species);

            var converted = EntityConverter.ConvertToType(loadedWithSav, kg.PKMType, out _);
            converted.Should().BeOfType<PK4HGEngine>();
            kg.EvaluateCompatibility(loadedWithSav).Should().BeEmpty();

            var encParty = new byte[mon.SIZE_PARTY];
            mon.WriteEncryptedDataParty(encParty);
            var encLoaded = FileUtil.GetSupportedFile(encParty, ".ek4", kg).Should().BeOfType<PK4HGEngine>().Subject;
            encLoaded.Species.Should().Be(mon.Species);
            encLoaded.Nickname.Should().Be(mon.Nickname);

            var decStored = new byte[mon.SIZE_STORED];
            mon.WriteDecryptedDataStored(decStored);
            FileUtil.TryGetPKM(decStored, out var pkStored, ".pk4", kg).Should().BeTrue();
            var storedLoaded = pkStored.Should().BeOfType<PK4HGEngine>().Subject;
            storedLoaded.Species.Should().Be(mon.Species);
            storedLoaded.Nickname.Should().Be(mon.Nickname);
        }

        // 2. High-ID Gen 9 Kindred Gold mon compatibility check (Pecharunt #1075, Malignant Chain #922, Heavy-Duty Boots #1120)
        var pecharunt = kg.BlankPKM;
        pecharunt.ApplySetDetails(new ShowdownSet("""
            Pecharunt @ Heavy-Duty Boots
            Ability: Poison Puppeteer
            Timid Nature
            - Malignant Chain
            """));
        kg.EvaluateCompatibility(pecharunt).Should().BeEmpty();

        // 3. EntityBlank and vanilla PK4 -> PK4HGEngine conversion
        EntityBlank.GetBlank(typeof(PK4HGEngine)).Should().BeOfType<PK4HGEngine>();
        var vanilla = new PK4 { Species = 155, Nickname = "Cyndaquil", Move1 = 33 };
        var toKg = EntityConverter.ConvertToType(vanilla, typeof(PK4HGEngine), out _).Should().BeOfType<PK4HGEngine>().Subject;
        toKg.Species.Should().Be(155);
        toKg.Nickname.Should().Be("Cyndaquil");

        // 4. EntitySummary & LegalityFormatting report Tandemaus (not Cetoddle!) and exact KG moves
        var strings = GameInfo.GetStrings(GameLanguage.DefaultLanguage);
        var summary = new TestEntitySummary(tandemaus, strings);
        summary.Species.Should().Be("Tandemaus");
        summary.Move1.Should().Be("Pound");
        summary.Move2.Should().Be("Baby-Doll Eyes");
        summary.Ability.Should().Be("Pickup");

        var la = new LegalityAnalysis(tandemaus);
        var ctx = LegalityLocalizationContext.Create(la);
        var lines = new List<string>();
        LegalityFormatting.AddEncounterInfo(ctx, lines);
        lines.Should().Contain(l => l.Contains("Tandemaus", StringComparison.Ordinal));
        lines.Should().NotContain(l => l.Contains("Cetoddle", StringComparison.Ordinal));
    }
}
