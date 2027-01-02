using System;
using System.IO;
using System.Numerics;
using AEAssist4.CombatRoutine.Contracts;
using AEAssist4.Mechanics;
using Xunit;

namespace AEAssist4.CombatRoutine.Tests.Mechanics;

/// <summary>
/// Full-pipeline tests for AAC Heavyweight M2 Normal (m10ndaringdevils, Territory 1322):
/// verifies three-bucket ownership (actions, all 11 headmarkers, tethers 372/380/381),
/// non-ownership of Omen-backed auto-sensed actions (46495/46496/47247),
/// Hot Impact (46464/HM 259), Deep Impact (46465/HM 344), Alley-Oop Inferno (46471/HM 660),
/// Xtreme Spectacular beam width 20y (46499) and follow-up raidwides (46555/47049),
/// Hot Aerial tower (46476), and clean teardown on EventCast/CastFinished.
/// </summary>
public sealed class M10NDaringDevilsMechanicsTests
{
    private const uint TerritoryM10N = 1322u;
    private const uint OidRedHot = 0x4B53u;
    private const uint OidDeepBlue = 0x4B54u;
    private const uint OidXtremeBros = 0x4BDEu;
    private const uint OidPuddleAlleyOopInferno = 0x1EBF31u;
    private const uint OidPuddlePyrorotation = 0x1EBF32u;
    private const uint OidPuddleCutbackBlaze = 0x1EBF34u;
    private const uint OidPuddleBlastingSnap = 0x1EBF35u;

    private const uint AidHotImpact = 46464u;
    private const uint AidDeepImpact = 46465u;
    private const uint AidAlleyOopInfernoCast = 46470u;
    private const uint AidAlleyOopInfernoAoe = 46471u;
    private const uint AidPyrotationResolve = 46473u;
    private const uint AidHotAerialTower = 46476u;
    private const uint AidCutbackBlazeResolve = 46479u;
    private const uint AidSickSwellKb = 46481u;
    private const uint AidMaelstromCone1 = 46495u;
    private const uint AidMaelstromCone2 = 46496u;
    private const uint AidDeepVarialAuto = 47247u;
    private const uint AidXtremeSpectacularBeam = 46499u;
    private const uint AidXtremeSpectacularPulse = 46555u;
    private const uint AidXtremeSpectacularFinale = 47049u;
    private const uint AidBlastingSnapCone = 46505u;
    private const uint AidPlungingSnapCone = 46506u;

    private const uint IconHotImpact = 259u;
    private const uint IconDeepImpact = 344u;
    private const uint IconPyrotation = 659u;
    private const uint IconAlleyOopInferno = 660u;
    private const uint IconCutbackBlaze = 664u;
    private const uint IconInsaneAirBlue = 635u;
    private const uint IconInsaneAirRed = 636u;
    private const uint IconInsaneAirArrow1 = 651u;
    private const uint IconInsaneAirMark1 = 661u;
    private const uint IconInsaneAirMark2 = 662u;
    private const uint IconInsaneAirArrow2 = 665u;

    private const uint TetherSickSwell = 372u;
    private const uint TetherWatersnaking = 380u;
    private const uint TetherFiresnaking = 381u;

    private const ulong SelfPlayerId = 0x1000_0001UL;
    private const ulong AllyId = 0x1000_0002UL;
    private const ulong RedHotId = 0x4000_0100UL;
    private const ulong DeepBlueId = 0x4000_0101UL;
    private const ulong BrosId = 0x4000_0102UL;

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AEAssist4.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("AEAssist4.sln not found.");
    }

    private static EncounterScriptLoadResult LoadScript(out string tempDir)
    {
        tempDir = Path.Combine(Path.GetTempPath(), $"ae4_m10n_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var scriptPath = Path.Combine(
            FindRepoRoot(),
            "data", "packs", "_official", "duties", "m10ndaringdevils", "scripts", "M10ndaringdevilsEncounterScript.cs");
        var loaded = new EncounterScriptCompiler().CompileFromFiles([scriptPath], tempDir);
        Assert.True(loaded.Succeeded, $"M10N compile failed: {loaded.ErrorSummary}");
        Assert.NotNull(loaded.Script);
        return loaded;
    }

    private static void TryDeleteTempDir(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Ignore transient temp cleanup failures.
        }
    }

    private static bool ContainsId(ReadOnlySpan<uint> span, uint target)
    {
        for (var i = 0; i < span.Length; i++)
        {
            if (span[i] == target)
                return true;
        }
        return false;
    }

    private static EntitySnapshot MakeBoss(ulong id, uint dataId, Vector2 posXZ) => new(
        id, dataId, CombatEntityCategory.Hostile, new Vector3(posXZ.X, 0f, posXZ.Y), 3f, 0f,
        false, false, null, null, true, true, false, true, 10_000_000u, 10_000_000u, 0u, 0u, null)
    {
        ObjectKind = EntityObjectKind.BattleNpc
    };

    private static EntitySnapshot MakePlayerEntity(ulong id, Vector2 posXZ) => new(
        id, 0u, CombatEntityCategory.PartyMember, new Vector3(posXZ.X, 0f, posXZ.Y), 0.5f, 0f,
        false, false, null, null, true, false, false, true, 150_000u, 150_000u, 10_000u, 10_000u, null)
    {
        ObjectKind = EntityObjectKind.Player
    };

    private static EntitySnapshot MakeEventObj(ulong id, uint dataId, Vector2 posXZ, float facingRad = 0f, byte eventState = 0) => new(
        id, dataId, CombatEntityCategory.Friendly, new Vector3(posXZ.X, 0f, posXZ.Y), 0.5f, facingRad,
        false, false, null, null, false, false, false, false, 0u, 0u, 0u, 0u, null)
    {
        ObjectKind = EntityObjectKind.EventObj,
        EventState = eventState
    };

    private static float Step(
        EncounterModule module,
        EncounterWorldTracker tracker,
        EncounterMechanicSink sink,
        long nowMs,
        ref ulong frameIdx,
        Vector2 selfXZ,
        EntitySnapshot[] entities,
        CombatEvent[] events)
    {
        var frame = new CombatFrame
        {
            Header = new CombatFrameHeader(nowMs, TerritoryM10N, frameIdx++),
            Player = new PlayerSnapshot(
                SelfPlayerId, JobId.Paladin, 100, new Vector3(selfXZ.X, 0f, selfXZ.Y), 0f,
                150_000u, 150_000u, 10_000u, 10_000u, false, false, null, null, false, true, RedHotId)
            { Role = JobRole.Tank },
            Entities = entities,
            Party = new PartyMemberSnapshot[]
            {
                new(0, SelfPlayerId, JobId.Paladin, 100, 150_000u, 150_000u, 10_000u, 10_000u, false)
                { Role = JobRole.Tank, PositionYalms = new Vector3(selfXZ.X, 0f, selfXZ.Y) },
                new(1, AllyId, JobId.WhiteMage, 100, 120_000u, 120_000u, 10_000u, 10_000u, false)
                { Role = JobRole.Healer, PositionYalms = new Vector3(105f, 0f, 100f) }
            },
            Statuses = Array.Empty<StatusSnapshot>(),
            Events = new CombatEventBatch(
                Math.Max(0L, nowMs - 16L),
                nowMs,
                new EventLoss(EventLossKind.Complete, null),
                events)
        };
        var world = tracker.ProcessFrame(in frame, activeModule: module);
        sink.BeginFrame(world.NowSec);
        module.Update(in world);
        module.Emit(in world, sink);
        return world.NowSec;
    }

    [Fact]
    public void Ownership_RegistersAllVerifiedBuckets_AndLeavesOmenAutoSensedActionsOpen()
    {
        using var loaded = LoadScript(out var tempDir);
        try
        {
            var module = Assert.IsAssignableFrom<EncounterModule>(loaded.Script);
            var tracker = new EncounterWorldTracker();
            var sink = new EncounterMechanicSink();
            ulong frameIdx = 1UL;
            EntitySnapshot[] entities =
            [
                MakePlayerEntity(SelfPlayerId, new Vector2(100f, 104f)),
                MakePlayerEntity(AllyId, new Vector2(105f, 100f)),
                MakeBoss(RedHotId, OidRedHot, new Vector2(100f, 100f)),
                MakeBoss(DeepBlueId, OidDeepBlue, new Vector2(100f, 94f))
            ];

            Step(module, tracker, sink, 10_000L, ref frameIdx, new Vector2(100f, 104f), entities, Array.Empty<CombatEvent>());

            Assert.True(sink.HasArenaBounds);
            Assert.Equal(ArenaBoundsKind.Rect, sink.ArenaBounds.Kind);
            Assert.Equal(20f, sink.ArenaBounds.Param1, 2);
            Assert.Equal(20f, sink.ArenaBounds.Param2, 2);

            // Actions owned.
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidHotImpact));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidDeepImpact));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidAlleyOopInfernoCast));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidAlleyOopInfernoAoe));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidPyrotationResolve));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidHotAerialTower));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidCutbackBlazeResolve));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidSickSwellKb));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidXtremeSpectacularBeam));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidXtremeSpectacularPulse));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidXtremeSpectacularFinale));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidBlastingSnapCone));
            Assert.True(ContainsId(sink.EngineOwnedActionIds, AidPlungingSnapCone));

            // Headmarkers owned (all 11 verified M10N markers).
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconHotImpact));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconDeepImpact));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconPyrotation));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconAlleyOopInferno));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconCutbackBlaze));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconInsaneAirBlue));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconInsaneAirRed));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconInsaneAirArrow1));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconInsaneAirMark1));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconInsaneAirMark2));
            Assert.True(ContainsId(sink.EngineOwnedHeadmarkerIds, IconInsaneAirArrow2));

            // Tethers owned (all 3 verified M10N tethers).
            Assert.True(ContainsId(sink.EngineOwnedTetherIds, TetherSickSwell));
            Assert.True(ContainsId(sink.EngineOwnedTetherIds, TetherWatersnaking));
            Assert.True(ContainsId(sink.EngineOwnedTetherIds, TetherFiresnaking));

            // Deliberately left to AutoHazardSensor.
            Assert.False(ContainsId(sink.EngineOwnedActionIds, AidMaelstromCone1));
            Assert.False(ContainsId(sink.EngineOwnedActionIds, AidMaelstromCone2));
            Assert.False(ContainsId(sink.EngineOwnedActionIds, AidDeepVarialAuto));
        }
        finally
        {
            TryDeleteTempDir(tempDir);
        }
    }

    [Fact]
    public void XtremeSpectacularBeam_UsesLuminaHalfWidth20_AndFollowUpRaidwidesEmitHint()
    {
        using var loaded = LoadScript(out var tempDir);
        try
        {
            var module = Assert.IsAssignableFrom<EncounterModule>(loaded.Script);
            var tracker = new EncounterWorldTracker();
            var sink = new EncounterMechanicSink();
            ulong frameIdx = 1UL;
            EntitySnapshot[] entities =
            [
                MakePlayerEntity(SelfPlayerId, new Vector2(100f, 104f)),
                MakeBoss(BrosId, OidXtremeBros, new Vector2(100f, 80f))
            ];

            Step(module, tracker, sink, 20_000L, ref frameIdx, new Vector2(100f, 104f), entities,
            [
                new CombatEvent(CombatEventKind.CastStarted, BrosId, AidXtremeSpectacularBeam, 20_000L, 1, 1UL, AuxiliaryValue: 7100u)
                {
                    EffectPositionYalms = new Vector3(100f, 0f, 80f)
                }
            ]);

            var foundBeam = false;
            for (var i = 0; i < sink.Hazards.Length; i++)
            {
                if (sink.Hazards[i].ActionId == AidXtremeSpectacularBeam && sink.Hazards[i].Kind == HazardKind.Rect)
                {
                    foundBeam = true;
                    Assert.Equal(50f, sink.Hazards[i].Param1, 2);
                    Assert.Equal(20f, sink.Hazards[i].Param2, 2);
                    Assert.True(sink.Hazards[i].StartSec >= sink.Hazards[i].EndSec - 0.5f);
                }
            }
            Assert.True(foundBeam, $"Expected 46499 Rect hazard; count={sink.Hazards.Length}, firstAid={(sink.Hazards.Length > 0 ? sink.Hazards[0].ActionId : 0u)}, firstKind={(sink.Hazards.Length > 0 ? sink.Hazards[0].Kind.ToString() : "none")}");
            Assert.True(sink.NextRaidwideInSec.HasValue);
            // KnownRaidwideActionIds records active/recently-fired Raidwide hints (46499 here);
            // 46555 and 47049 enter this span when their own cast events fire.
            Assert.True(ContainsId(sink.KnownRaidwideActionIds, AidXtremeSpectacularBeam));

            Step(module, tracker, sink, 27_200L, ref frameIdx, new Vector2(100f, 104f), entities,
            [
                new CombatEvent(CombatEventKind.CastFinished, BrosId, AidXtremeSpectacularBeam, 27_200L, 1, 2UL)
            ]);
            Assert.Equal(0, sink.Hazards.Length);
        }
        finally
        {
            TryDeleteTempDir(tempDir);
        }
    }

    [Fact]
    public void HotAerialTower_AndAlleyOopSpread_EmitAndClearCleanly()
    {
        using var loaded = LoadScript(out var tempDir);
        try
        {
            var module = Assert.IsAssignableFrom<EncounterModule>(loaded.Script);
            var tracker = new EncounterWorldTracker();
            var sink = new EncounterMechanicSink();
            ulong frameIdx = 1UL;
            EntitySnapshot[] entities =
            [
                MakePlayerEntity(SelfPlayerId, new Vector2(100f, 100f)),
                MakePlayerEntity(AllyId, new Vector2(105f, 100f)),
                MakeBoss(RedHotId, OidRedHot, new Vector2(100f, 95f))
            ];

            Step(module, tracker, sink, 30_000L, ref frameIdx, new Vector2(100f, 100f), entities,
            [
                new CombatEvent(CombatEventKind.CastStarted, RedHotId, AidHotAerialTower, 30_000L, 1, 3UL, AuxiliaryValue: 5700u)
                {
                    EffectPositionYalms = new Vector3(110f, 0f, 100f)
                },
                new CombatEvent(CombatEventKind.CastStarted, RedHotId, AidAlleyOopInfernoAoe, 30_000L, 2, 4UL, TargetObjectId: AllyId, AuxiliaryValue: 4700u)
                {
                    EffectPositionYalms = new Vector3(105f, 0f, 100f)
                }
            ]);

            Assert.True(sink.HasGoal);
            Assert.Equal(110f, sink.Goal.TargetPosition.X, 1);
            Assert.Equal(100f, sink.Goal.TargetPosition.Y, 1);

            var foundSpread = false;
            for (var i = 0; i < sink.Hazards.Length; i++)
            {
                if (sink.Hazards[i].ActionId == AidAlleyOopInfernoAoe && sink.Hazards[i].Kind == HazardKind.Circle)
                    foundSpread = true;
            }
            Assert.True(foundSpread);

            Step(module, tracker, sink, 36_000L, ref frameIdx, new Vector2(100f, 100f), entities,
            [
                new CombatEvent(CombatEventKind.CastFinished, RedHotId, AidHotAerialTower, 36_000L, 1, 5UL),
                new CombatEvent(CombatEventKind.ActionEffect, RedHotId, AidAlleyOopInfernoAoe, 36_000L, 2, 6UL, TargetObjectId: AllyId)
            ]);
            Assert.False(sink.HasGoal);
            Assert.Equal(0, sink.Hazards.Length);
        }
        finally
        {
            TryDeleteTempDir(tempDir);
        }
    }

    [Fact]
    public void FlameVoidzones_EmitAllFourEventObjTypes_AndClearOnEventState7OrDespawn()
    {
        using var loaded = LoadScript(out var tempDir);
        try
        {
            var module = Assert.IsAssignableFrom<EncounterModule>(loaded.Script);
            var tracker = new EncounterWorldTracker();
            var sink = new EncounterMechanicSink();
            ulong frameIdx = 1UL;

            const ulong pInferno = 0x4000_0501UL;
            const ulong pPyro = 0x4000_0502UL;
            const ulong pCutback = 0x4000_0503UL;
            const ulong pSnap = 0x4000_0504UL;

            EntitySnapshot[] activeEntities =
            [
                MakePlayerEntity(SelfPlayerId, new Vector2(100f, 100f)),
                MakeBoss(RedHotId, OidRedHot, new Vector2(100f, 95f)),
                MakeEventObj(pInferno, OidPuddleAlleyOopInferno, new Vector2(107f, 114f)),
                MakeEventObj(pPyro, OidPuddlePyrorotation, new Vector2(91f, 91f)),
                MakeEventObj(pCutback, OidPuddleCutbackBlaze, new Vector2(100f, 100f), facingRad: 0.809f),
                MakeEventObj(pSnap, OidPuddleBlastingSnap, new Vector2(87f, 100f), facingRad: -1.508f)
            ];

            Step(module, tracker, sink, 40_000L, ref frameIdx, new Vector2(100f, 100f), activeEntities, Array.Empty<CombatEvent>());

            Assert.Equal(4, sink.Hazards.Length);
            var seenInferno = false;
            var seenPyro = false;
            var seenCutback = false;
            var seenSnap = false;
            for (var i = 0; i < sink.Hazards.Length; i++)
            {
                var h = sink.Hazards[i];
                Assert.True(h.EndSec >= h.StartSec + 3500f);
                if (h.ActionId == AidAlleyOopInfernoAoe)
                {
                    seenInferno = true;
                    Assert.Equal(HazardKind.Circle, h.Kind);
                    Assert.Equal(5f, h.Param1, 2);
                }
                else if (h.ActionId == AidPyrotationResolve)
                {
                    seenPyro = true;
                    Assert.Equal(HazardKind.Circle, h.Kind);
                    Assert.Equal(6f, h.Param1, 2);
                }
                else if (h.ActionId == AidCutbackBlazeResolve)
                {
                    seenCutback = true;
                    Assert.Equal(HazardKind.Cone, h.Kind);
                    Assert.Equal(60f, h.Param1, 2);
                    Assert.InRange(h.Param2, 0.52f, 0.53f);
                }
                else if (h.ActionId == AidBlastingSnapCone)
                {
                    seenSnap = true;
                    Assert.Equal(HazardKind.Cone, h.Kind);
                    Assert.Equal(60f, h.Param1, 2);
                    Assert.InRange(h.Param2, 0.25f, 0.27f);
                }
            }
            Assert.True(seenInferno && seenPyro && seenCutback && seenSnap);

            // EventState == 7 must immediately stop emitting that voidzone even before actor despawn.
            EntitySnapshot[] state7Entities =
            [
                MakePlayerEntity(SelfPlayerId, new Vector2(100f, 100f)),
                MakeBoss(RedHotId, OidRedHot, new Vector2(100f, 95f)),
                MakeEventObj(pInferno, OidPuddleAlleyOopInferno, new Vector2(107f, 114f), eventState: 7),
                MakeEventObj(pPyro, OidPuddlePyrorotation, new Vector2(91f, 91f), eventState: 7)
            ];
            Step(module, tracker, sink, 41_000L, ref frameIdx, new Vector2(100f, 100f), state7Entities, Array.Empty<CombatEvent>());
            Assert.Equal(0, sink.Hazards.Length);
        }
        finally
        {
            TryDeleteTempDir(tempDir);
        }
    }

    [Fact]
    public void HotImpactWithActiveFirePuddles_Live0631CoordinatesAvoidsFirePuddle()
    {
        // Reproduces live T1322 06:31.397 (20270102_135858_T1322_SGE_0005.jsonl):
        // Four r=6y Hot Aerial fire puddles (0x1EBF32) sit at (91,91), (109,91), (109,109), (91,109),
        // while MT gets Hot Impact (HM 259 / 46464) at (95.92, 104.05).
        // Previously the solver saw hazards=1 and walked the healer into (95.02, 94.23) (dist 5.16y < 6y from (91,91)).
        // With M10nVoidzonesComponent active, the solver must avoid both 46464 and all four fire puddles.
        using var loaded = LoadScript(out var tempDir);
        try
        {
            var module = Assert.IsAssignableFrom<EncounterModule>(loaded.Script);
            var tracker = new EncounterWorldTracker();
            var sink = new EncounterMechanicSink();
            var solver = new HybridAvoidanceSolver();
            var ws = new SolverWorkspace();
            var cfg = SolverConfig.Default with { SafetyMarginYalms = 0.25f, SnapshotCushionSec = 0.45f, TurretModeEnabled = true };
            ulong frameIdx = 1UL;

            var mtPos = new Vector2(95.92f, 104.05f);
            var selfPos = new Vector2(96.98f, 101.47f);
            Vector2[] puddleCenters =
            [
                new(91f, 91f),
                new(109f, 91f),
                new(109f, 109f),
                new(91f, 109f)
            ];

            var entities = new EntitySnapshot[]
            {
                MakePlayerEntity(SelfPlayerId, selfPos),
                MakePlayerEntity(AllyId, mtPos),
                MakeBoss(RedHotId, OidRedHot, new Vector2(91f, 109f)),
                MakeEventObj(0x4000_0601UL, OidPuddlePyrorotation, puddleCenters[0]),
                MakeEventObj(0x4000_0602UL, OidPuddlePyrorotation, puddleCenters[1]),
                MakeEventObj(0x4000_0603UL, OidPuddlePyrorotation, puddleCenters[2]),
                MakeEventObj(0x4000_0604UL, OidPuddlePyrorotation, puddleCenters[3])
            };
            var frame = new CombatFrame
            {
                Header = new CombatFrameHeader(391_397L, TerritoryM10N, frameIdx++),
                Player = new PlayerSnapshot(
                    SelfPlayerId, JobId.Sage, 100, new Vector3(selfPos.X, 0f, selfPos.Y), 0f,
                    150_000u, 150_000u, 10_000u, 10_000u, false, false, null, null, false, true, RedHotId)
                { Role = JobRole.Healer },
                Entities = entities,
                Party = new PartyMemberSnapshot[]
                {
                    new(0, SelfPlayerId, JobId.Sage, 100, 150_000u, 150_000u, 10_000u, 10_000u, false)
                    { Role = JobRole.Healer, PositionYalms = new Vector3(selfPos.X, 0f, selfPos.Y) },
                    new(1, AllyId, JobId.Paladin, 100, 200_000u, 200_000u, 10_000u, 10_000u, false)
                    { Role = JobRole.Tank, PositionYalms = new Vector3(mtPos.X, 0f, mtPos.Y) }
                },
                Statuses = Array.Empty<StatusSnapshot>(),
                Events = new CombatEventBatch(
                    391_381L,
                    391_397L,
                    new EventLoss(EventLossKind.Complete, null),
                    new CombatEvent[]
                    {
                        new(CombatEventKind.Headmarker, AllyId, IconHotImpact, 391_397L, 4, 1UL, TargetObjectId: AllyId)
                    })
            };

            var world = tracker.ProcessFrame(in frame, activeModule: module);
            sink.BeginFrame(world.NowSec);
            module.Update(in world);
            module.Emit(in world, sink);

            Assert.Equal(5, sink.Hazards.Length);

            var domain = WalkableDomain.FromArena(module.CurrentBounds.ToArenaBounds());
            var combat = CombatValueField.CreateRanged(new Vector2(100f, 100f), maxRangeYalms: 25f);
            var player = SolverPlayerState.Standing(selfPos, 6.0f);
            var res = solver.Solve(ws, in domain, sink.Hazards, HardConstraintBuffer.Empty, in combat, in player, world.NowSec, in cfg);

            Assert.NotEqual(SolveTier.Unavoidable, res.Tier);
            Assert.True(res.PlanNeedsMove);
            Assert.True(
                Vector2.Distance(res.TargetPoint, mtPos) >= 6.0f + cfg.SafetyMarginYalms - 0.05f,
                $"Target {res.TargetPoint} must clear 46464 tankbuster at {mtPos}.");
            foreach (var c in puddleCenters)
            {
                Assert.True(
                    Vector2.Distance(res.TargetPoint, c) >= 6.0f + cfg.SafetyMarginYalms - 0.05f,
                    $"Target {res.TargetPoint} walked into fire puddle at {c} (dist={Vector2.Distance(res.TargetPoint, c):F2}).");
            }

            // Also verify 00:26 Alley-Oop Inferno puddle spawned directly under player at (107, 114) steers outside r=5y.
            var puddlePos = new Vector2(107f, 114f);
            EntitySnapshot[] infernoEntities =
            [
                MakePlayerEntity(SelfPlayerId, puddlePos),
                MakeBoss(RedHotId, OidRedHot, new Vector2(100f, 100f)),
                MakeEventObj(0x4000_0701UL, OidPuddleAlleyOopInferno, puddlePos)
            ];
            var tInferno = Step(module, tracker, sink, 400_000L, ref frameIdx, puddlePos, infernoEntities, Array.Empty<CombatEvent>());
            var infernoPlayer = SolverPlayerState.Standing(puddlePos, 6.0f);
            var resInferno = solver.Solve(ws, in domain, sink.Hazards, HardConstraintBuffer.Empty, in combat, in infernoPlayer, tInferno, in cfg);
            Assert.True(resInferno.PlanNeedsMove);
            Assert.True(
                Vector2.Distance(resInferno.TargetPoint, puddlePos) >= 5.0f + cfg.SafetyMarginYalms - 0.05f,
                $"Target {resInferno.TargetPoint} stayed inside Alley-Oop Inferno puddle at {puddlePos}.");
        }
        finally
        {
            TryDeleteTempDir(tempDir);
        }
    }
}
