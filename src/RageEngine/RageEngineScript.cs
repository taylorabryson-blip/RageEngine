// Nomad Rage Engine - runtime core (ThunderScript, loaded automatically from RageEngine.dll).
// Compiled against the game's real ThunderRoad API. Every subsystem runs inside Guard(): if one call doesn't exist
// in this game build, that one feature switches itself off (logged once) and everything else keeps running.
using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript : ThunderScript
    {
        public const string Version = "1.1";
        const int MaxTracked = 20;
        const float ScanInterval = 0.5f;
        const float TickInterval = 0.05f;
        const float WitnessRadius = 12f;
        const float MinBalance = 0.05f;

        internal sealed class NpcState
        {
            public Creature creature;
            public float gunHitAt76, crumpleUntil76; public bool crumpled76; public bool headLives78; public int gunHits90; public float lodNext90, lodLast90, hpMult90, fistAt90, hpCapAt90; public float gunHitDecay90, poison90, poisonShow90; public int armChunks90; public float headShotAt83, floorCheck83; public int armHurt84; public float armHurtUntil84, armNext84; public Transform tuck84; public int gait85, gaitSide85, gaitLast85 = -1; public float gaitNext85, gaitSpeed85 = 1f; public Vector3 gaitHeading85; public float limbRollAt87, limbShotAt87, legHitDecay87; public int legHits87;   // 0.76: shot dead - he drops where he stands
            public int organs93, organsHit93; public float organDieAt93, organNext93, weak93, nextBloodVomit93; public bool breathless93, suffocating93, secondHeartUsed93; public int chunkCount93, gunRound94, downStage95; public float shotMeter95, shotMeterAt95, shotNext95, downAt95, writheUntil95, writheNext95, clutchAt95, flail95, gutFold95; public Vector3 lastShotDir95, lastShotPoint95, downDir95; public RagdollPart lastShotPart95; public float nextChunk93, onsetRoar93, wipeNose93; public int cardio93;   // 0.93: organs
            public int gen54, life54; public bool deadSeen54;   // 0.54: which slot generation / which life of the body this state belongs to
            // 0.54 combat: exhaustion, defense beats, counters, recovery (Combat54.cs)
            public float exert54, lastExertAt54, lastAtk54, lastActive54, nextWinded54, nextGassed54, guardBreakUntil54, counterBoostUntil54, recoverUntil54, nextBeat54, counterAt54, counterHit54, lastCounter54;
            public int atkCount54, hitsSeen54, profile54, repeat54, staggerWas54; public bool dodgeWas54, downWas54, recovering54;
            public BrainData brainInst54; public BrainModuleMelee melee54; public BrainModuleDefense def54; public BrainModuleHitReaction hit54; public BrainModuleDetection det54; public BrainModuleMove move54;
            public float[] defO54, meleeO54, detO54; public string percKey54;
            // 0.54 patrols / noises (Patrol54.cs)
            public int pat54, heardTag54; public float patUntil54, movedAt54, nextLook54, heardSeen54; public Vector3 home54, patTo54, lastPos54; public bool homeSet54, walking54, alertWas54, urgent54;
            public Personality personality;
            public bool active;
            // balance & muscles
            public float balance = 1f, fatigue;
            public float looseUntil, looseAmount, looseDuration; public RagdollPart.Type looseParts;
            public RagdollPart.Type limpParts;            // permanently dead limbs (broken / cut / stump)
            public bool pinOverridden;
            // pain & injuries
            public float pain; public RagdollPart.Type brokenParts; public bool jawBroken; public float jawSkew;
            public float bleedRate, bleedAccum; public bool bloodInAirway; public float nextCoughTime;
            public List<GameObject> boneMeshes = new List<GameObject>();
            // wounds
            public bool leftArmDead, rightArmDead, legWounded; public float eyeBloodUntil;
            public Transform clutchAnchor; public Vector3 clutchBase; public Side clutchSide;
            internal readonly List<Spot10> stages10 = new List<Spot10>(), craters10 = new List<Spot10>(); public float headLoss10;   // 1.0
            internal Clip98 flinch98; public float flinchAt98, flinchLen98; public bool flinchMirror98;   // 0.98
            public bool clutching, clutchWipe; public float clutchUntil, nextReclutch;
            // choke
            public float chokeTime, knockedOutUntil, nextChokeFx;
            // trauma
            public bool dismembered, fleeing, brave, lostLeg, revivedFromSlice; public float nextScream, dismemberTime;
            public bool adrenalineUsed, onAdrenaline, finalKill; public float adrenalineEnd;
            public bool witnessShocked;
            // physical state system
            public float lastReactTime = -10f;
            public Posture posture;
            public float downSince, stayDown, shakyUntil, shakyDuration = 1f, nextWrithe, lastSpeedMult = -1f;
            public bool cancelGetUpSet;
            public float braceUntil, flailUntil, nextReflex;
            public bool reflexLeft, reflexRight;
            public Transform reflexAnchorL, reflexAnchorR;
            // toughness (most NPCs can take a punch; a few have a glass jaw)
            public float toughness = 1f; public bool glassJaw;
            // dying moments
            public bool dying, dyingUsed; public float dyingStart, dyingEnd; public Vector3 lastHitDir;
            // bruises
            public List<Bruise> bruises = new List<Bruise>();
            // muscles / pain / shock
            public HashSet<RagdollPart> scaledParts = new HashSet<RagdollPart>();
            public bool musclesActive;
            public float weakArmLUntil, weakArmRUntil, nextTremble, nextWince;
            public float headHits, bodyHits, exchangeStart, nextMoodShift, nextSlip, nextFearPause, nextStruggle; public int hitsTaken, hitsLanded; public RagdollPart grabbedPart; public bool pryAnchor; public Side prySide;
            public bool cantStand, stanceOn; public float nextFootwork, nextNeckGrab;
            // 0.19 senses / traits / surrender / stability / diagnostics
            public float trConfidence, trAggression, trAwareness, trLoyalty, trPatience, trRisk, voicePitch = 1f, punchPrefJab = 0.45f, idlePhase; public int guardStyle;
            public Vector3 heardPos, lookAt, seenPos, gazeTarget, idleLookPos, saccade, stumbleDir; public Stim heardKind;
            public float heardAt, lookUntil, habituation, lastStartle, nextSight, seenAt, nextNearMiss, nextIdle, nextIdleLook, nextFriendCheck, nextSaccade;
            public bool lostSight, inCombat, surrendered, surrenderBroken, settled, cradling, limbPainted;
            public Quaternion[] eyeRest; public Vector3[] eyeAxis, eyeAim;
            public float surrenderSince, aloneSince; public int surrenderPose; public Transform surrenderL, surrenderR, cradleAnchor;
            public Collider lastSrcCol; public float lastSrcTime; public float[] regionReactUntil = new float[4]; public int glancing;
            public float stumbleUntil, nextStumbleStep, nextDazeSway, downQuietSince, stuckTime, lastNavFail, navPauseUntil, nextSpacing, fixerUntil, nextConflictLog, nextCradle;
            public int stumbleSteps, navFails, switchIdx; public List<(Rigidbody, float, float)> settleOrig;
            public float[] switchLog = new float[8]; public Behavior[] switchSeq = new Behavior[8];
            public float nextBlockCheck; public bool getUpBlocked;
            public SkinnedMeshRenderer faceSmr; public int faceShape = -1; public Side cradleSide;
            public float trackedAt;
            // 0.20 brawl / vanilla integration
            public RagdollPart.Type buckleLegs; public float buckleUntil, koDeathAt, pullDoneAt, nextPullTry, beckonUntil, nextInviteCheck, nextFlankStep, chargeUntil, nextDodge, pointAtUntil, nextFace;
            public bool knockedOut, announcedFists, invited, fairFighter, waiting, shocked, origArmGrabDisarm, origArmStabDisarm, disarmPatched; public RagdollHand pullHand; public Transform pointAnchor, beckonAnchor;
            public FaceAnimator.Expression lastFace = FaceAnimator.Expression.Neutral; public int scarMask;
            // 0.21
            // 0.24 biogenesis
            public List<BioFx> bioFx = new List<BioFx>(); public bool bioDirty, bioActive, bioNoQuit, bioSetCantStand; public int bioSealed, bioIndicatorComp = -1, bioXVisual = -1;
            public float bioLastTick, bioTough = 1f, bioPain = 1f, bioBalance = 1f, bioReact = 1f, bioStrength = 1f, bioFlinch = 1f, bioSpeed = 1f, bioDmg = 1f, bioHeight = 1f, bioBaseHeight, bioNextPaint, bioNextHalluc, bioLastStandUntil, bioNextRestore, bioAllyBoostUntil;
            public GameObject bioIndicator; public List<GameObject> bioVisualObjs = new List<GameObject>(); public RagdollPart bioSite; public Vector3 bioSiteLocal; public Color irisOrig = Color.white;
            // 0.23 toxins / HP scaling / held
            public int tox = -1, toxStage, toxFlags; public float toxDose, toxStart, toxNext, hpK, heldUntil, grabY;
            // 0.25 gore interactions
            public List<RageEngineScript.ActiveRx> labRx = new List<RageEngineScript.ActiveRx>(); public string labSerum = ""; public float labUntil; public bool labRebirthUsed;
            public bool stealthKilled, punchedThrough, neckSnapped, paralysed, ally, castPrevL, castPrevR, neckGrabL, neckGrabR; public float neckGrabAt, neckSnapUsedAt, eyeTintKey = -1f, injectFlashUntil, nextRegenStep, regenGlowUntil; public Color labColor, injectColor; public int ribsL, ribsR, bodyShots; public float faceDepth, nextShrugLog, groundSince, nextGroundAct, groundSwingUntil, faceDmg, nextFaceCave; public bool crawlFlip; public int faceStage, fingersOut, ribsOut; public float powerHitAt = -10f, hpT = 1f, bigHitAt = -10f; public Transform shoulderAnchor; public Side shoulderSide; public bool shoulderOn; public float occiput, gutShots, nextVomit, vomitUntil, nextVomitSpurt, chokeBloodSince, nextChokeCough, convulseUntil, nextConvulse, hpOverride; public float[] eyeDmg = new float[2]; public bool hasKnife, knifeOut, knifePending; public List<RageEngineScript.Knot> knots = new List<RageEngineScript.Knot>(); public bool passedOut; public int headSaves; public float saltsT; public int[] comboPlan, comboLast; public int comboIdx; public bool punchFirst; public GameObject fxMark; public bool spineShrugged, regenClean; public float nextSpineShrug; public float mouthT, integrity = 100f, nextIntegrityTrip; public int[] blackEye = new int[4];
            public bool noseBroken, gutImpaled; public int teethLost, gouged; public float throatCutUntil, nextSpurt, gougeT; public RagdollPart throatPart, gutPart; public Vector3 throatLocal; public Vector3[] eyeScale; public bool hpScaled; public RagdollPart toxPart; public Vector3 toxLocal;
            // 0.22 gore / physics
            public List<BruiseSpot> bruiseSpots = new List<BruiseSpot>(); public List<WoundSpot> woundSpots = new List<WoundSpot>(); public int swellCount; public float nextGroundBlood, skull = 100f, followUntil, defSkill = 0.6f, nextDefense; public GameObject pool; public Vector3 followBase; public float[] defOrig; public bool defPatched;
            // 0.22 pressure points
            public float[] ppZone = new float[(int)PZ.Count], ppFatigue = new float[(int)PZ.Count], ppLastHit = new float[(int)PZ.Count]; public int[] ppStage = new int[(int)PZ.Count];
            public bool ppCritical, ppDirty; public float ppSpeed = 1f, ppLastTick, ppNextClutch, ppNextFumble, ppNextBreath, ppSinkStart, ppSinkUntil;
            public float drunk, drunkPhase, lastDrunkTick, nextLurch, nextDrunkGroan, koWakeAt, fistsAt = -100f; public int drunkStage; public RagdollPart.Type koLimbs;
            public Item ownWeapon; internal NpcRecord identity; public bool diedFinal;
            public int punchPhase, comboLeft, blocks, looseL, looseR; public float punchT, nextPunch, punchTempo, blockUntil; public Side punchSide; public PunchType punchType; public Vector3 punchFrom; public Transform punchAnchor; public bool punchLanded, punchAimHead;
            public Vector3 jawAxis; public float jawOpenCur, lastShank; public int shanks;
            public int ribsBroken; public float nextRibWince, nextWinded, ribHesitateAt, ribGuardAt; public RagdollPart ribPart; public Vector3 ribLocal;
            public float shock, shockDeathAt;
            public Quaternion jawRest; public bool jawTorn; public float jawSwing, jawSwingVel; public Vector3 lastHeadPos;
            public float nextHitSfx;
            // 0.10
            public float deathTime, daze, physUntil, lastSlamTime = -10f, nextTear, nextEyeWipe;
            public bool physForced, spineBroken, headCrushed, headPopped49, noGasp, brawler;
            public int craters;
            // 0.11
            public Transform headMesh; public Vector3 headScale;
            public bool scleraTinted; public Color scleraOrig;
            public float stressLA, stressRA, stressLL, stressRL;
            public float unarmedSince, nextFistThink, nextThrow, nextGuard, guardUntil, rearmUntil, throwAt;
            public Item throwItem; public Side throwSide; public bool throwing;
            // 0.14 musculature, agony, eyes
            public float[] muscles = new float[2 * (int)Mu.Count]; public bool musclesDirty, gripBlockL, gripBlockR, eyesWereShut;
            public float holdFatigueL, holdFatigueR, agonyUntil, eyesShutUntil; public int blindEyes;
            public bool impaled49; public int stuckReach49;
            public bool fxSkull57, fxIcon57; public float dodgeAt57, lastDodge57, dodgeCheck59, yankAt59; public float gunCalm60, gunReady60, gunCheck60, gunTriggerUp60, gunFiredAt60, gunPlayerHp60; public int gunShot60 = -1, gunBurst60, gunItems60, gunMiss60; public bool gunLoadout60, gunAiming60, gunTriggerDown60; public Vector3 gunAimAt60, gunVel60; public Side gunHand60 = Side.Right; public Transform gunAnchor60; public Item pickup61; public Side pickupSide61; public float pickupAt61, pickupStep61, gunHpBefore61; public Transform pickupAnchor61; public bool artery62; public float bareSince63; public RagdollPart arteryPart62; public Vector3 arteryLocal62; public float nextSpurt62, diedAt62; public bool gunslinger61, gunMoveSet61; public float mvClose61, mvStrMin61, mvStrMax61, mvBack61; public int dodgeKind59; public Vector3 yankRef59; public float perkAt56, selfHitAt57, coatHitAt57, toxReactAt57; public Item coatHitItem57; public RagdollPart[] limbPart57 = new RagdollPart[2]; public float[] limbGrabAt57 = new float[2]; public float limbSnapUsed57; public GameObject wp57; public bool pat57Tried, unc57; public float jawDmg51, nextBump51, nextLife51, aimedFor51, nextAim51, brutalSeen51 = -100f, nextBody51, nextLick51, nextNod51, lookedAt51, morale51 = 1f; public int bumps51, wounds51; public RagdollPart lastWoundPart51; public HashSet<Creature> bodiesSeen51;   // 0.51
            
            public float energyAt50, brain50, concussUntil50, throatPunchAt50 = -10f, shockEnd50, nextDumb50, fireAt50, burnTime50, nextChar50, fireOutAt50, flingPeak50, flingAt50, nextFloat50; public Vector3 energyPt50, flingDir50; public RagdollPart energyPart50; public int charMarks50; public bool energyBig50, shockScarred50, ash50, fireDecided50, fireWins50, fireRoll50;   // 0.50
             public float heldAt49 = -10f, nextReach49, nextTaunt49, nextFearVoice49, nextKnife49, forceFall47, mustFall49, downSince49, lowDrop49; public bool loadoutDone47; public float nextDodge47, nextPickup47, nextShare47;   // 0.47
            public bool will44, wearOn44, vomitHold44, gutsOut44; public float nextNeckGrab44; public float wear44, wearSpeed44 = 1f, nextWear44;   // 0.44
            public bool hound43, deepSleep43; public float next43, rage43, burnout43, rageMaxAt43, magnetNext43, prof43, profAnim43, profDelay43, profRec43, despUntil43, despNext43; public int despPose43; public Item magnetItem43; public BrainModuleMelee profMelee43; public BrainModuleHitReaction profHit43; public Transform despL43, despR43;   // 0.43
            public int beatHits42; public float beatAt42, nextJawHold42, nextBlindSwing42; public bool blind42; public WaveSpawner wave42;   // 0.42
            // 0.15 hit director
            public float nextDirected, clutchAt, impaleSince, nextThrash, nextImpaleScream, rushUntil, airTime;
            public RagdollPart clutchAtPart, impalePart; public Vector3 clutchAtPoint; public bool clutchAtBoth, rushUsed, clutching2;
            public Item impaleItem; public Transform clutchAnchor2;
            // 0.16 RMSS / RNAS / physical profile / pinning / ground watchdogs
            public float[] tagUntil = new float[(int)Tag.Count], tagIntensity = new float[(int)Tag.Count];
            public Ability[] caps = new Ability[(int)Cap.Count];
            public bool rnasDirty, blindMoving, pinned; public float rnasNext, behaviorSince, retrieveUntil, retrieveFirstTry, badWeaponUntil, blindMoveFlip, pinCheckAt, clipTime;
            public Behavior behavior; public int retrieveTries; public Item retrieveTarget, badWeapon; public Collider[] impaleCols;
            public float noseBleedUntil, nextNoseDrip; public int blackEyes, bruisesPainted;
            public AdrenProfile adrenProfile; public float balanceStability = 1f, painSensitivity = 1f;
            public Transform guardL, guardR;
            // 0.12
            public float lastHitTime = -10f, nextStagger, allowFallUntil, lastGrabTime = -10f, phantomAskedAt = -10f;
            public Item phantom, lastGrabbed; public bool phantomPending;
            public Ragdoll.State prevState = Ragdoll.State.Standing; public int blockedFalls; public float blockWindowStart;
            // 0.13
            public float coreUntil, spawnTime = -1f, meleeOffUntil, healthCheckAt; public bool healthApplied, meleeOff;
            public Mesh baked; public float bakedAt = -10f;
            // 0.55: random stats
            public Material fxMarkMat56; public Color fxMarkCol56;
            public int vary55; public float varyHp55 = 1f, varySpeed55 = 1f, varyHeight55;
        }

        readonly NpcState[] pool = new NpcState[MaxTracked];
        readonly Dictionary<Creature, NpcState> byCreature = new Dictionary<Creature, NpcState>(MaxTracked);
        float nextScan, nextTick;
        internal static RageEngineScript instance;
        internal static string modFolder;

        // ---------------- feature guards ----------------
        static readonly HashSet<string> disabled = new HashSet<string>();
        internal static void Guard(string feature, Action a)
        {
            if (disabled.Contains(feature) || Muted42(feature)) return;
            try { a(); }
            catch (Exception e) { Fail42(feature, e); }
        }
        /// 0.42: hot loops call features directly (no closure per call) - On() before, Fail42() in the catch.
        internal static bool On(string feature) => !disabled.Contains(feature) && !Muted42(feature) && !AiBlocked70(feature);
        internal static void Fail42(string feature, Exception e)
        {
            if (e is MissingMethodException || e is MissingFieldException || e is TypeLoadException || e is MissingMemberException)
            {
                disabled.Add(feature);
                Debug.LogWarning($"[RageEngine] '{feature}' disabled: not available in this game version ({e.Message})");
            }
            else
            {
                NoteError42(feature); Trace11.Line("ERROR in " + feature + ": " + e);
                if (debugLog) Debug.LogWarning($"[RageEngine] {feature}: {e.GetType().Name} {e.Message}");
            }
        }
        internal static void Log(string msg) { Trace11.Line(msg); if (debugLog) Debug.Log("[RageEngine] " + msg); }

        // ---------------- lifecycle ----------------
        public override void ScriptLoaded(ModManager.ModData modData)
        {
            base.ScriptLoaded(modData);
            instance = this;
            try { modFolder = modData.fullPath; } catch { }
            myModData = modData;
            { try { Trace11.Open(Version); } catch { } }
            { if (On("sounds")) try { Sfx.LoadAll(modFolder); } catch (System.Exception __ge) { Fail42("sounds", __ge); } }
            { if (On("textures")) try { TexGen.LoadFiles(modFolder); } catch (System.Exception __ge) { Fail42("textures", __ge); } }
            { if (On("models")) try { BoneModels.Load(modFolder); } catch (System.Exception __ge) { Fail42("models", __ge); } }
        }

        public override void ScriptEnable()
        {
            base.ScriptEnable();
            instance = this;
            for (int i = 0; i < MaxTracked; i++) pool[i] = new NpcState();
            { if (On("events.kill")) try { EventManager.onCreatureKill += OnCreatureKill; } catch (System.Exception __ge) { Fail42("events.kill", __ge); } }
            { if (On("events.slice")) try { EventManager.onRagdollSliced += OnRagdollSliced; } catch (System.Exception __ge) { Fail42("events.slice", __ge); } }
            { if (On("events.unload")) try { EventManager.onLevelUnload += OnLevelUnload; } catch (System.Exception __ge) { Fail42("events.unload", __ge); } }
            { if (On("events.spawn54")) try { EventManager.onCreatureSpawn += OnSpawn54; } catch (System.Exception __ge) { Fail42("events.spawn54", __ge); } }
            { if (On("events.despawn54")) try { EventManager.onCreatureDespawn += OnDespawn54; } catch (System.Exception __ge) { Fail42("events.despawn54", __ge); } }
            { if (On("events.parry54")) try { EventManager.onCreatureAttackParry += OnParry54; } catch (System.Exception __ge) { Fail42("events.parry54", __ge); } }
            { if (On("audit54")) try { StartupAudit54(); } catch (System.Exception __ge) { Fail42("audit54", __ge); } }
            { if (On("dupes56")) try { CheckDuplicates56(); } catch (System.Exception __ge) { Fail42("dupes56", __ge); } }
            Debug.Log("[RageEngine] Rage Engine " + Version + " enabled (grounded=" + groundedReactions + ", deaths by other mod=" + DeathsHandledElsewhere + ")");
        }

        public override void ScriptDisable()
        {
            { if (On("events.kill")) try { EventManager.onCreatureKill -= OnCreatureKill; } catch (System.Exception __ge) { Fail42("events.kill", __ge); } }
            { if (On("events.slice")) try { EventManager.onRagdollSliced -= OnRagdollSliced; } catch (System.Exception __ge) { Fail42("events.slice", __ge); } }
            { if (On("events.unload")) try { EventManager.onLevelUnload -= OnLevelUnload; } catch (System.Exception __ge) { Fail42("events.unload", __ge); } }
            { if (On("events.spawn54")) try { EventManager.onCreatureSpawn -= OnSpawn54; } catch (System.Exception __ge) { Fail42("events.spawn54", __ge); } }
            { if (On("events.despawn54")) try { EventManager.onCreatureDespawn -= OnDespawn54; } catch (System.Exception __ge) { Fail42("events.despawn54", __ge); } }
            { if (On("events.parry54")) try { EventManager.onCreatureAttackParry -= OnParry54; } catch (System.Exception __ge) { Fail42("events.parry54", __ge); } }
            ReleaseAll();
            { if (On("steal")) try { RestoreStealFlags(); } catch (System.Exception __ge) { Fail42("steal", __ge); } }
            Guard("slowmo", () => { if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled) TimeManager.StopSlowMotion(); });
            { if (On("roster")) try { SaveRosterIfDirty(true); } catch (System.Exception __ge) { Fail42("roster", __ge); } }
            { if (On("grounded")) try { UngroundAll(); } catch (System.Exception __ge) { Fail42("grounded", __ge); } }
            base.ScriptDisable();
        }

        void UpdateCore()
        {
            if (!modEnabled) { if (byCreature.Count > 0) ReleaseAll(); return; }
            if (OrgansOnly) { if (byCreature.Count > 0) ReleaseAll(); { if (On("settings")) try { TickSettingsSave(); } catch (System.Exception __ge) { Fail42("settings", __ge); } } return; }                  // 0.47: only the organs (they run from the hit event)
            { if (On("life54")) try { Flush54(); } catch (System.Exception __ge) { Fail42("life54", __ge); } }                                                      // 0.54: a body the game handed to someone new drops the old injuries first
            float now = Time.time;
            // muscles every frame while a reaction is running, so the game's own pin updates can't cancel it
            for (int i = 0; i < MaxTracked; i++)
            {
                var m = pool[i];
                if (!m.active || m.creature == null) continue;
                if ((now < m.looseUntil || m.limpParts != 0 || m.musclesActive || m.pain > 0.05f || now < m.weakArmLUntil || now < m.weakArmRUntil || m.dying) && On("muscles"))
                    try { TickMuscles(m); } catch (Exception e) { Fail42("muscles", e); }
                if (keepStanding51) try { GuardKnockdown(m); } catch (Exception e) { Fail42("antifall", e); }
                if (On("handwatch")) try { HandWatchdog(m); } catch (Exception e) { Fail42("handwatch", e); }
                if (now < m.followUntil && now >= m.heldUntil && On("follow")) try { FollowBody(m); } catch (Exception e) { Fail42("follow", e); }
                if (fistFighting && m.punchPhase != 0 && !m.shocked && On("punch")) try { TickPunch(m); } catch (Exception e) { Fail42("punch", e); }
            }
            { if (On("ikwatch")) try { IkWatchdog(); } catch (System.Exception __ge) { Fail42("ikwatch", __ge); } }                                                  // 0.22: map-centre fix
            { if (On("rage")) try { TickRageMoment(); } catch (System.Exception __ge) { Fail42("rage", __ge); } }
            if (now >= nextScan) { nextScan = now + ScanInterval; { if (On("scan")) try { ScanForNpcs(); } catch (System.Exception __ge) { Fail42("scan", __ge); } } { if (On("roster")) try { SaveRosterIfDirty(); } catch (System.Exception __ge) { Fail42("roster", __ge); } } }
            { if (On("coats")) try { TickCoats(); } catch (System.Exception __ge) { Fail42("coats", __ge); } }
            { if (On("devices")) try { TickDevices(); } catch (System.Exception __ge) { Fail42("devices", __ge); } }
            { if (On("corpses")) try { TickCorpses(); } catch (System.Exception __ge) { Fail42("corpses", __ge); } }
            { if (On("castinput")) try { PollCastInput(); } catch (System.Exception __ge) { Fail42("castinput", __ge); } }
            { if (On("self")) try { TickSelf(); } catch (System.Exception __ge) { Fail42("self", __ge); } }
            { if (On("cheats")) try { TickCheats28(); } catch (System.Exception __ge) { Fail42("cheats", __ge); } }
            { if (On("settings")) try { TickSettingsSave(); } catch (System.Exception __ge) { Fail42("settings", __ge); } }
            { if (On("pending")) try { TickPending(); } catch (System.Exception __ge) { Fail42("pending", __ge); } }
            { if (On("combat54")) try { TickCombat54(); } catch (System.Exception __ge) { Fail42("combat54", __ge); } }
            { if (On("arsenal55")) try { TickArsenal55(); } catch (System.Exception __ge) { Fail42("arsenal55", __ge); } }
            { if (On("icons90")) try { TickIcons90(); } catch (System.Exception __ge) { Fail42("icons90", __ge); } }
            { if (On("later56")) try { TickLater56(); } catch (System.Exception __ge) { Fail42("later56", __ge); } }
            { if (On("paint56")) try { SkinPaint.Flush(); } catch (System.Exception __ge) { Fail42("paint56", __ge); } }
            if (now >= nextTick)
            {
                float dt = TickInterval;
                nextTick = now + TickInterval;
                var me90 = Player.local != null && Player.local.creature != null ? Player.local.creature.transform.position : Vector3.zero;
                for (int i = 0; i < MaxTracked; i++)
                {
                    var s = pool[i];
                    if (!s.active || s.creature == null) continue;
                    if (s.life54 != LifeOf54(s.creature)) continue;                          // 0.54: not his body any more - Flush54 releases it
                    s.deadSeen54 = s.creature.isKilled;
                    // 0.90: level of detail - the full 20 Hz only for the living near you; far away 5 Hz, long dead 2 Hz
                    float step = TickInterval;
                    if (s.creature.isKilled && s.deathTime > 0f && now - s.deathTime > 8f) step = 0.5f;
                    else if ((s.creature.transform.position - me90).sqrMagnitude > 14f * 14f) step = 0.2f;
                    if (now < s.lodNext90) continue;
                    float sdt = s.lodLast90 > 0f ? Mathf.Min(now - s.lodLast90, 0.6f) : dt;
                    s.lodLast90 = now; s.lodNext90 = now + step;
                    TickNpc42(s, sdt);
                    if (s.daze > 0f) s.daze = Mathf.Max(0f, s.daze - 0.08f * recoverySpeed * sdt);
                }
            }
        }

        public override void ScriptLateUpdate()
        {
            base.ScriptLateUpdate();
            if (!modEnabled) return;
            if (!OrgansOnly) { if (On("life54")) try { Flush54(); } catch (System.Exception __ge) { Fail42("life54", __ge); } }
            { if (On("joints11")) try { Joints11(); } catch (System.Exception __ge) { Fail42("joints11", __ge); } }
            { if (On("jaw")) try { LateUpdateJaws(); } catch (System.Exception __ge) { Fail42("jaw", __ge); } }
            { if (On("eyes")) try { LateUpdateCorpses(); } catch (System.Exception __ge) { Fail42("eyes", __ge); } }
            { if (On("faces")) try { LateUpdateFaces(); } catch (System.Exception __ge) { Fail42("faces", __ge); } }
            { if (On("eyes2")) try { LateUpdateLivingEyes(); } catch (System.Exception __ge) { Fail42("eyes2", __ge); } }
            { if (On("gore")) try { LateUpdateCrushedHeads(); } catch (System.Exception __ge) { Fail42("gore", __ge); } }
            { if (On("mocap98")) try { LateMocap98(); } catch (System.Exception __ge) { Fail42("mocap98", __ge); } }
            { if (On("frame49")) try { Frame49(); } catch (System.Exception __ge) { Fail42("frame49", __ge); } }
            { if (On("bars52")) try { LateUpdateBars52(); } catch (System.Exception __ge) { Fail42("bars52", __ge); } }
            if (eyeHides49.Count > 0) { if (On("eyehide49")) try { LateUpdateEyeHides49(); } catch (System.Exception __ge) { Fail42("eyehide49", __ge); } }
        }

        // ---------------- tracking ----------------
        void ScanForNpcs()
        {
            var list = Creature.allActive;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || c.isPlayer || !c.loaded) continue;
                if (c.isKilled && !byCreature.ContainsKey(c)) continue;
                if (!byCreature.ContainsKey(c)) Track(c);
            }
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active) continue;
                if (!InWorld(s.creature)) Release(s);           // despawned / pooled: put the body back first
                else if (Respawned(s)) { var rc = s.creature; Log($"{rc.name} was re-used by the game: fresh state"); Release(s); Track(rc); }
                else if (!s.healthApplied && Time.time >= s.healthCheckAt) ApplyHealth(s);
                else if (s.healthApplied && Time.time >= s.hpCapAt90) { s.hpCapAt90 = Time.time + 2f; CapHealth90(s); }
            }
        }

        void Track(Creature c)
        {
            NpcState s = null;
            int active = 0; for (int i = 0; i < MaxTracked; i++) if (pool[i].active) active++;
            if (active >= PerfTracked) return;                                         // 0.34: performance mode
            for (int i = 0; i < MaxTracked; i++) if (!pool[i].active) { pool[i] = new NpcState(); s = pool[i]; break; }   // 0.98: every man gets a brand-new state - nothing carried over from the last one
            if (s == null) return;
            Reset(s);
            { if (On("fresh80")) try { Fresh80(c); } catch (System.Exception __ge) { Fail42("fresh80", __ge); } }   // 0.80: a new man never wears the last one's wounds
            { if (On("ik")) try { ClearOurIk(c, null); } catch (System.Exception __ge) { Fail42("ik", __ge); } }                                       // 0.22: a recycled body may carry an old anchor
            s.active = true; s.creature = c;
            s.gen54 = ++genSeq54; s.life54 = LifeOf54(c); s.deadSeen54 = false;          // 0.54: this state now belongs to this life of this body
            s.personality = personalitiesEnabled ? Personality.Pick(UnityEngine.Random.value) : Personality.All[0];
            s.brave = UnityEngine.Random.value < s.personality.bravery;
            float glassChance = s.personality.type == PersonalityType.Nervous ? 0.25f : s.personality.type == PersonalityType.Aggressive ? 0.05f : 0.12f;
            s.glassJaw = false;                                                       // 0.34: nobody drops from one punch
            s.toughness = s.glassJaw ? 0.55f : UnityEngine.Random.Range(0.9f, 1.5f)
                          * (s.personality.type == PersonalityType.Aggressive || s.personality.type == PersonalityType.Confident ? 1.2f : 1f) * npcToughness;
            // 0.16: individual physical profile (no player sliders - every NPC is different)
            s.balanceStability = UnityEngine.Random.Range(0.75f, 1.3f) * s.personality.postureStrength;
            s.painSensitivity = UnityEngine.Random.Range(0.8f, 1.15f) * (s.personality.type == PersonalityType.Nervous ? 1.1f : s.personality.type == PersonalityType.Aggressive ? 0.85f : 1f);   // 0.21: narrower - a poke shouldn't floor anyone
            s.adrenProfile = PickAdrenProfile(s);
            { if (On("identity")) try { AssignIdentity(s); } catch (System.Exception __ge) { Fail42("identity", __ge); } }
            { if (On("meshcheck")) try { SkinPaint.LogReadable(c); } catch (System.Exception __ge) { Fail42("meshcheck", __ge); } }
            { if (On("traits")) try { RollTraits(s); } catch (System.Exception __ge) { Fail42("traits", __ge); } }
            s.fairFighter = (s.brave || s.personality.type == PersonalityType.Confident || s.personality.type == PersonalityType.Aggressive) && UnityEngine.Random.value < 0.35f;
            { if (On("vanilla")) try { VanillaOnTrack(s); } catch (System.Exception __ge) { Fail42("vanilla", __ge); } }
            { if (On("scars")) try { ShowOldScars(s); } catch (System.Exception __ge) { Fail42("scars", __ge); } }
            { if (On("pressure")) try { ApplyPersistentZones(s, s.identity); } catch (System.Exception __ge) { Fail42("pressure", __ge); } }
            { if (On("defense")) try { DefenseOnTrack(s); } catch (System.Exception __ge) { Fail42("defense", __ge); } }
            { if (On("prof")) try { ProfOnTrack(s); } catch (System.Exception __ge) { Fail42("prof", __ge); } }
            { if (On("vary55")) try { Vary55(s); } catch (System.Exception __ge) { Fail42("vary55", __ge); } }                                          // 0.55: Weak / Normal / Tough / Elite
            { if (On("face61")) try { FaceTrack61(c); } catch (System.Exception __ge) { Fail42("face61", __ge); } }                                     // 0.61: his true face back first
            { if (On("iris")) try { s.irisOrig = Iris61(c); } catch (System.Exception __ge) { Fail42("iris", __ge); } }
            { if (On("enhanced")) try { MaybeSpawnEnhanced(s); } catch (System.Exception __ge) { Fail42("enhanced", __ge); } }
            { if (On("face")) try { SkinPaint.FindFace(s); } catch (System.Exception __ge) { Fail42("face", __ge); } }
            s.rnasDirty = true;
            s.trackedAt = Time.time; s.wp57 = null; s.pat57Tried = false; s.unc57 = false;
            byCreature[c] = s;
            { if (On("events.damage")) try { c.OnDamageEvent += OnCreatureDamaged; } catch (System.Exception __ge) { Fail42("events.damage", __ge); } }
            { if (On("events.contact")) try { c.ragdoll.OnContactStartEvent += OnContact; } catch (System.Exception __ge) { Fail42("events.contact", __ge); } }
            { if (On("spawn")) try { s.spawnTime = c.spawnTime; } catch (System.Exception __ge) { Fail42("spawn", __ge); } }
            ApplyHealth(s);
            { if (On("personality")) try { c.locomotion.globalMoveSpeedMultiplier.Add(SpeedHandler, s.personality.moveSpeed); } catch (System.Exception __ge) { Fail42("personality", __ge); } }
            s.brawler = IsBrawler(c);
            { if (On("grounded")) try { GroundBrain(s); } catch (System.Exception __ge) { Fail42("grounded", __ge); } }
            Guard("eyes", () => { s.scleraOrig = c.GetColor(Creature.ColorModifier.EyesSclera); s.scleraTinted = true; });
            if (tougherLimbs) ToughenLimbs(s, true);
            Log($"tracking {c.name} as {s.personality.type}{(s.brave ? " (brave)" : "")} durability {s.toughness:0.00} balance {s.balanceStability:0.00} pain {s.painSensitivity:0.00} adrenaline {s.adrenProfile}{(s.glassJaw ? " GLASS JAW" : "")}");
        }

        /// The game re-uses NPC bodies: a body that died and came back (new spawn time) is a NEW person - before 0.13 it
        /// kept the old one's broken jaw pose / crushed head / injuries (the "deformed heads" on new spawns).
        static bool Respawned(NpcState s)
        {
            bool r = false;
            Guard("spawn", () => { float t = s.creature.spawnTime; r = s.spawnTime >= 0f && t > s.spawnTime + 0.01f; });
            return r;
        }

        /// Health multiplier on every NPC, applied once their health is set up (retried until it sticks).
        static void ApplyHealth(NpcState s)
        {
            var c = s.creature;
            s.healthCheckAt = Time.time + 1f;
            float npcHealth = s.hpOverride > 0f ? s.hpOverride : RageEngineScript.npcHealth;      // 0.28: mixed waves give each NPC his own HP
            if (npcHealth <= 0f || c.isKilled) { s.healthApplied = true; { if (On("hpscale")) try { ScaleByHp(s); } catch (System.Exception __ge) { Fail42("hpscale", __ge); } } return; }
            Guard("health", () =>
            {
                // 0.92: closed loop. The multiplier we put on is corrected from what his max health actually turned out to
                // be (the game may not recompute it at once, and other modifiers stack with ours), so it can't run away.
                // Hard cap: 1000 HP.
                float target = Mathf.Clamp(npcHealth, 1f, MaxNpcHp90);
                float max = c.maxHealth;
                if (max <= 1f) return;
                if (s.hpMult90 <= 0f) { c.healthModifier.Remove(HealthHandler); s.hpMult90 = 1f; max = c.maxHealth; if (max <= 1f) return; }
                float mult = Mathf.Clamp(s.hpMult90 * target / max, 0.001f, 1000f);
                c.healthModifier.Remove(HealthHandler);
                c.healthModifier.Add(HealthHandler, mult);
                s.hpMult90 = mult;
                if (c.maxHealth > 1f)
                {
                    if (c.currentHealth > c.maxHealth || !s.healthApplied) c.currentHealth = c.maxHealth;
                    s.healthApplied = Mathf.Abs(c.maxHealth - target) < target * 0.05f + 1f;
                }
                Log($"{c.name} health -> {c.currentHealth:0}/{c.maxHealth:0} HP (target {target:0})");
                if (s.healthApplied) ScaleByHp(s);
            });
        }

        /// 0.92: nobody goes over this, whatever stacks on him (random stats, serums, the game's own scaling).
        internal const float MaxNpcHp90 = 1000f;

        /// 0.92: every couple of seconds - if anything pushed an NPC's max health past the cap, pull it back.
        static void CapHealth90(NpcState s)
        {
            var c = s.creature;
            if (c == null || c.isKilled || npcHealth <= 0f && s.hpOverride <= 0f) return;
            if (c.maxHealth <= MaxNpcHp90 * 1.02f) return;
            Guard("hp.cap", () =>
            {
                float m = s.hpMult90 > 0f ? s.hpMult90 : 1f;
                float mult = Mathf.Clamp(m * MaxNpcHp90 / c.maxHealth, 0.001f, 1000f);
                c.healthModifier.Remove(HealthHandler); c.healthModifier.Add(HealthHandler, mult); s.hpMult90 = mult;
                if (c.currentHealth > c.maxHealth) c.currentHealth = c.maxHealth;
                Log($"{c.name}: health capped to {c.maxHealth:0}");
            });
        }

        static void Reset(NpcState s)
        {
            { if (On("gouged")) try { RestoreGouged(s); } catch (System.Exception __ge) { Fail42("gouged", __ge); } }
            Wipe54(s);                                                                    // 0.54: every plain field back to a new NPC's value first
            s.stealthKilled = s.punchedThrough = s.neckSnapped = s.paralysed = s.ally = s.castPrevL = s.castPrevR = s.neckGrabL = s.neckGrabR = s.spineShrugged = s.regenClean = s.crawlFlip = s.passedOut = s.knifeOut = s.knifePending = false; s.hasKnife = UnityEngine.Random.value < 0.65f; s.nextKnife49 = 0f; s.occiput = s.gutShots = s.nextVomit = s.vomitUntil = s.nextVomitSpurt = s.chokeBloodSince = s.nextChokeCough = s.convulseUntil = s.nextConvulse = s.hpOverride = 0f; s.hpT = 1f; s.eyeDmg[0] = s.eyeDmg[1] = 0f; s.headSaves = 0; s.saltsT = 0f; ClearKnots(s); s.ribsL = s.ribsR = s.bodyShots = s.faceStage = s.fingersOut = s.ribsOut = 0; s.faceDepth = s.nextShrugLog = s.groundSince = s.nextGroundAct = s.groundSwingUntil = s.faceDmg = s.nextFaceCave = 0f; s.comboPlan = s.comboLast = null; s.nextSpineShrug = 0f; s.neckGrabAt = s.neckSnapUsedAt = s.injectFlashUntil = s.nextRegenStep = s.regenGlowUntil = 0f; s.eyeTintKey = -1f; if (s.fxMark != null) UnityEngine.Object.Destroy(s.fxMark); s.fxMark = null; s.mouthT = s.nextIntegrityTrip = 0f; s.integrity = 100f; System.Array.Clear(s.blackEye, 0, s.blackEye.Length);
            s.energyAt50 = s.brain50 = s.concussUntil50 = s.shockEnd50 = s.nextDumb50 = s.fireAt50 = s.burnTime50 = s.nextChar50 = s.fireOutAt50 = s.flingPeak50 = s.flingAt50 = s.nextFloat50 = 0f; s.throatPunchAt50 = -10f; s.energyPart50 = null; s.charMarks50 = 0; s.shockScarred50 = s.ash50 = s.fireDecided50 = s.fireWins50 = s.fireRoll50 = false;
            s.jawDmg51 = s.nextBump51 = s.nextLife51 = s.aimedFor51 = s.nextAim51 = s.nextBody51 = s.nextLick51 = s.nextNod51 = s.lookedAt51 = 0f; s.brutalSeen51 = Time.time; s.morale51 = 1f; s.bumps51 = s.wounds51 = 0; s.lastWoundPart51 = null; s.bodiesSeen51?.Clear();
            s.impaled49 = false; s.stuckReach49 = 0; s.heldAt49 = -10f; s.nextReach49 = 0f; s.nextTaunt49 = s.nextFearVoice49 = 0f; s.forceFall47 = 0f; s.mustFall49 = 0f; s.downSince49 = 0f; s.lowDrop49 = 0f; s.loadoutDone47 = false; s.gunLoadout60 = s.gunAiming60 = s.gunTriggerDown60 = false; s.gunCalm60 = s.gunCheck60 = 0f; s.gunHitAt76 = s.crumpleUntil76 = 0f; s.crumpled76 = false; s.headLives78 = false; s.gunHits90 = 0; s.lodNext90 = s.lodLast90 = s.hpMult90 = s.fistAt90 = s.hpCapAt90 = 0f; s.gunHitDecay90 = s.poison90 = s.poisonShow90 = 0f; s.armChunks90 = 0; s.headShotAt83 = s.floorCheck83 = 0f; s.armHurt84 = 0; s.armHurtUntil84 = s.armNext84 = 0f; s.gait85 = 0; s.gaitSide85 = 0; s.gaitLast85 = -1; s.gaitNext85 = 0f; s.gaitSpeed85 = 1f; s.gaitHeading85 = Vector3.zero; s.limbRollAt87 = s.limbShotAt87 = s.legHitDecay87 = 0f; s.legHits87 = 0; s.gunMiss60 = 0; s.pickup61 = null; s.gunslinger61 = s.gunMoveSet61 = false; s.artery62 = false; s.arteryPart62 = null; s.diedAt62 = 0f; s.nextDodge47 = s.nextPickup47 = s.nextShare47 = 0f;
            s.will44 = s.wearOn44 = s.vomitHold44 = s.gutsOut44 = false; s.nextNeckGrab44 = 0f; s.wear44 = 0f; s.wearSpeed44 = 1f; s.nextWear44 = 0f;
            s.hound43 = s.deepSleep43 = false; s.next43 = s.rage43 = s.burnout43 = s.rageMaxAt43 = s.magnetNext43 = s.despUntil43 = s.despNext43 = 0f; s.despPose43 = 0; s.magnetItem43 = null;
            if (s.despL43 != null) UnityEngine.Object.Destroy(s.despL43.gameObject); if (s.despR43 != null) UnityEngine.Object.Destroy(s.despR43.gameObject); s.despL43 = s.despR43 = null;
            s.beatHits42 = 0; s.beatAt42 = s.nextJawHold42 = s.nextBlindSwing42 = 0f; s.blind42 = false; s.wave42 = null;
            s.noseBroken = s.gutImpaled = false; s.teethLost = 0; s.throatCutUntil = s.nextSpurt = 0f; s.throatPart = s.gutPart = null;
            s.balance = 1f; s.fatigue = 0f; s.looseUntil = 0f; s.looseAmount = 0f; s.looseParts = 0; s.limpParts = 0; s.pinOverridden = false;
            s.pain = 0f; s.brokenParts = 0; s.jawBroken = false; s.bleedRate = 0f; s.bleedAccum = 0f; s.bloodInAirway = false; s.nextCoughTime = 0f;
            s.leftArmDead = s.rightArmDead = s.legWounded = false; s.eyeBloodUntil = 0f; s.clutching = false; s.clutchWipe = false; s.nextReclutch = 0f;
            s.chokeTime = 0f; s.knockedOutUntil = 0f; s.nextChokeFx = 0f;
            s.dismembered = s.fleeing = s.lostLeg = s.revivedFromSlice = false; s.nextScream = 0f; s.dismemberTime = -10f; s.adrenalineUsed = s.onAdrenaline = s.finalKill = false; s.adrenalineEnd = 0f;
            s.witnessShocked = false;
            s.lastReactTime = -10f; s.posture = Posture.Steady; s.downSince = 0f; s.stayDown = 0f; s.shakyUntil = 0f; s.shakyDuration = 1f;
            s.nextWrithe = 0f; s.lastSpeedMult = -1f; s.cancelGetUpSet = false; s.braceUntil = s.flailUntil = s.nextReflex = 0f;
            s.reflexLeft = s.reflexRight = false;
            s.scaledParts.Clear(); s.musclesActive = false; s.weakArmLUntil = s.weakArmRUntil = s.nextTremble = s.nextWince = 0f;
            s.headHits = s.bodyHits = s.exchangeStart = s.nextMoodShift = s.nextSlip = s.nextFearPause = s.nextStruggle = 0f; s.hitsTaken = s.hitsLanded = 0; s.grabbedPart = null; s.pryAnchor = false;
            s.cantStand = s.stanceOn = false; s.nextFootwork = s.nextNeckGrab = 0f;
            s.trConfidence = s.trAggression = s.trAwareness = s.trLoyalty = s.trPatience = s.trRisk = 0.5f; s.voicePitch = 1f; s.guardStyle = 0;
            s.heardAt = s.lookUntil = s.habituation = s.lastStartle = s.nextSight = s.seenAt = s.nextNearMiss = s.nextIdle = s.nextIdleLook = s.nextFriendCheck = s.nextSaccade = 0f;
            s.lostSight = s.inCombat = s.surrendered = s.surrenderBroken = s.settled = s.cradling = s.limbPainted = false; s.eyeRest = null;
            s.surrenderSince = s.aloneSince = 0f; s.lastSrcCol = null; s.lastSrcTime = 0f; for (int k = 0; k < 4; k++) s.regionReactUntil[k] = 0f; s.glancing = 0;
            s.stumbleUntil = s.nextStumbleStep = s.nextDazeSway = s.downQuietSince = s.stuckTime = s.lastNavFail = s.navPauseUntil = s.nextSpacing = s.fixerUntil = s.nextConflictLog = s.nextCradle = 0f;
            s.stumbleSteps = s.navFails = s.switchIdx = 0; s.settleOrig?.Clear(); s.faceSmr = null; s.faceShape = -1;
            s.buckleLegs = 0; s.buckleUntil = s.koDeathAt = s.pullDoneAt = s.nextPullTry = s.beckonUntil = s.nextInviteCheck = s.nextFlankStep = s.chargeUntil = s.nextDodge = s.pointAtUntil = s.nextFace = 0f;
            s.bioFx.Clear(); s.bioDirty = s.bioActive = s.bioNoQuit = s.bioSetCantStand = false; s.bioSealed = 0; s.bioIndicatorComp = s.bioXVisual = -1; s.bioVisualObjs.Clear(); s.bioIndicator = null; s.bioSite = null;
            s.bioLastTick = s.bioBaseHeight = s.bioNextPaint = s.bioNextHalluc = s.bioLastStandUntil = s.bioNextRestore = s.bioAllyBoostUntil = 0f; s.bioTough = s.bioPain = s.bioBalance = s.bioReact = s.bioStrength = s.bioFlinch = s.bioSpeed = s.bioDmg = s.bioHeight = 1f;
            s.downStage95 = 0; s.shotMeter95 = s.shotMeterAt95 = s.shotNext95 = s.downAt95 = s.writheUntil95 = s.writheNext95 = s.clutchAt95 = s.flail95 = s.gutFold95 = 0f; s.lastShotPart95 = null;   // 0.95
            s.organs93 = s.organsHit93 = s.chunkCount93 = s.cardio93 = 0; s.organDieAt93 = s.organNext93 = s.weak93 = s.nextBloodVomit93 = s.nextChunk93 = s.onsetRoar93 = s.wipeNose93 = 0f; s.breathless93 = s.suffocating93 = s.secondHeartUsed93 = false;   // 0.93
            s.tox = -1; s.toxStage = s.toxFlags = 0; s.toxDose = s.toxStart = s.toxNext = s.hpK = s.heldUntil = s.grabY = 0f; s.hpScaled = false; s.toxPart = null;
            s.bruiseSpots.Clear(); s.woundSpots.Clear(); s.swellCount = 0; s.nextGroundBlood = 0f; s.skull = SkullIntegrity; s.followUntil = 0f; s.nextDefense = 0f; s.pool = null; s.defOrig = null; s.defPatched = false;
            ClearDrunk(s); ClearPressure(s); s.koWakeAt = 0f; s.fistsAt = -100f; s.koLimbs = 0;
            s.knockedOut = s.announcedFists = s.invited = s.fairFighter = s.waiting = s.shocked = s.disarmPatched = false; s.pullHand = null; s.lastFace = FaceAnimator.Expression.Neutral; s.scarMask = 0;
            s.ownWeapon = null; s.identity = null; s.diedFinal = false;
            s.punchPhase = s.comboLeft = s.blocks = s.looseL = s.looseR = 0; s.punchT = s.nextPunch = s.punchTempo = s.blockUntil = 0f; s.punchLanded = false;
            s.jawAxis = Vector3.zero; s.jawOpenCur = s.lastShank = 0f; s.shanks = 0;
            s.ribsBroken = 0; s.nextRibWince = s.nextWinded = s.ribHesitateAt = s.ribGuardAt = 0f; s.ribPart = null; s.shock = 0f; s.shockDeathAt = 0f;
            s.jawTorn = false; s.jawSwing = s.jawSwingVel = 0f; s.nextHitSfx = 0f;
            s.deathTime = 0f; s.daze = 0f; s.physUntil = 0f; s.lastSlamTime = -10f; s.nextTear = 0f; s.nextEyeWipe = 0f;
            s.physForced = s.spineBroken = s.headCrushed = s.headPopped49 = s.noGasp = s.brawler = false; s.craters = 0;
            s.coreUntil = 0f; s.spawnTime = -1f; s.meleeOffUntil = 0f; s.healthCheckAt = 0f; s.healthApplied = false; s.meleeOff = false; s.bakedAt = -10f;
            s.lastHitTime = -10f; s.nextStagger = 0f; s.allowFallUntil = 0f; s.lastGrabTime = -10f; s.phantomAskedAt = -10f; s.phantom = null; s.lastGrabbed = null; s.phantomPending = false; s.prevState = Ragdoll.State.Standing; s.blockedFalls = 0; s.blockWindowStart = 0f;
            s.headMesh = null; s.headPopped49 = false; s.scleraTinted = false; s.stressLA = s.stressRA = s.stressLL = s.stressRL = 0f;
            s.unarmedSince = s.nextFistThink = s.nextThrow = s.nextGuard = s.guardUntil = s.rearmUntil = s.throwAt = 0f; s.throwItem = null; s.throwing = false;
            for (int i = 0; i < s.muscles.Length; i++) s.muscles[i] = 0f;
            s.musclesDirty = s.gripBlockL = s.gripBlockR = s.eyesWereShut = false; s.holdFatigueL = s.holdFatigueR = s.agonyUntil = s.eyesShutUntil = 0f; s.blindEyes = 0;
            s.nextDirected = s.clutchAt = s.impaleSince = s.nextThrash = s.nextImpaleScream = s.rushUntil = s.airTime = 0f;
            s.clutchAtPart = s.impalePart = null; s.clutchAtBoth = s.rushUsed = s.clutching2 = false; s.impaleItem = null;
            ClearTags(s);
            s.rnasDirty = s.blindMoving = s.pinned = false; s.rnasNext = s.behaviorSince = s.retrieveUntil = s.retrieveFirstTry = s.badWeaponUntil = s.blindMoveFlip = s.pinCheckAt = s.clipTime = 0f;
            s.behavior = Behavior.Normal; s.retrieveTries = 0; s.retrieveTarget = s.badWeapon = null; s.impaleCols = null;
            s.noseBleedUntil = s.nextNoseDrip = 0f; s.blackEyes = 0; s.bruisesPainted = 0;
            s.adrenProfile = AdrenProfile.None; s.balanceStability = s.painSensitivity = 1f;
            s.toughness = 1f; s.glassJaw = false; s.dying = s.dyingUsed = false; s.dyingStart = s.dyingEnd = 0f; s.lastHitDir = Vector3.zero;
        }

        static readonly object HealthHandler = new object();
        static readonly object SpeedHandler = new object(), InjuryHandler = new object(), WoundHandler = new object(), PinHandler = new object();

        void Release(NpcState s)
        {
            var c = s.creature;
            { if (On("fibres71")) try { ClearFibres71(s); } catch (System.Exception __ge) { Fail42("fibres71", __ge); } }
            ForgetCarve75(s); Forget79(s);
            { if (On("anatomy.clear")) try { Clear78(s); } catch (System.Exception __ge) { Fail42("anatomy.clear", __ge); } }
            { if (On("identity")) try { CloseIdentity(s); } catch (System.Exception __ge) { Fail42("identity", __ge); } }
            if (c != null)
            {
                { if (On("events.damage")) try { c.OnDamageEvent -= OnCreatureDamaged; } catch (System.Exception __ge) { Fail42("events.damage", __ge); } }
                { if (On("events.contact")) try { c.ragdoll.OnContactStartEvent -= OnContact; } catch (System.Exception __ge) { Fail42("events.contact", __ge); } }
                { if (On("health")) try { c.healthModifier.Remove(HealthHandler); } catch (System.Exception __ge) { Fail42("health", __ge); } }
                Guard("posture", () => { ReleaseReflexes(s); SetCancelGetUp(s, false); });
                Guard("personality", () =>
                {
                    c.locomotion.globalMoveSpeedMultiplier.Remove(PostureHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(SpeedHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(InjuryHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(WoundHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(RibHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(DrunkHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(PPHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(ToxHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(BioHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(RnasMoveHandler);
                    c.locomotion.globalMoveSpeedMultiplier.Remove(RushHandler);
                    c.locomotion.allowMove = true;
                    if (s.blind42 && s.move54 != null) s.move54.allowMove = true;                    // 0.61
                    if (s.gunMoveSet61) GunMove61(s, null);
                });
                { if (On("wounds")) try { ClearWounds(s); } catch (System.Exception __ge) { Fail42("wounds", __ge); } }
                { if (On("musculature")) try { ClearMusculature(s); } catch (System.Exception __ge) { Fail42("musculature", __ge); } }
                if (s.physForced) SetForcePhysic(s, false);
                Guard("fists", () => { if (s.punchPhase != 0) EndPunch(s, true); ReleaseGuard(s); DropPhantom(s); });
                { if (On("ik")) try { ClearOurIk(c, s); } catch (System.Exception __ge) { Fail42("ik", __ge); } }
                { if (On("defense")) try { DefenseOnRelease(s); } catch (System.Exception __ge) { Fail42("defense", __ge); } }
                { if (On("prof")) try { ProfOnRelease(s); } catch (System.Exception __ge) { Fail42("prof", __ge); } }
                { if (On("combat54")) try { CombatOnRelease54(s); } catch (System.Exception __ge) { Fail42("combat54", __ge); } }                          // 0.54: the game's guard / dodge / riposte / senses values back
                { if (On("bio")) try { ClearBio(s); } catch (System.Exception __ge) { Fail42("bio", __ge); } }
                { if (On("lab")) try { ClearLab(s); } catch (System.Exception __ge) { Fail42("lab", __ge); } }
                Guard("eyetint", () => { if (s.eyeTintKey > -1.5f && s.eyeTintKey != -1f) c.SetColor(s.irisOrig, Creature.ColorModifier.EyesIris, true); s.eyeTintKey = -1f; if (s.fxMark != null) UnityEngine.Object.Destroy(s.fxMark); s.fxMark = null; });
                { if (On("eyes-rest")) try { RestoreEyes(s); } catch (System.Exception __ge) { Fail42("eyes-rest", __ge); } }
                { if (On("gouged")) try { RestoreGouged(s); } catch (System.Exception __ge) { Fail42("gouged", __ge); } }                                 // 0.54: put gouged eyes back on THIS body (Reset runs after the body is gone)
                { if (On("vanilla")) try { VanillaOnRelease(s); } catch (System.Exception __ge) { Fail42("vanilla", __ge); } }
                Guard("face", () => { if (s.faceSmr != null && s.faceShape >= 0) s.faceSmr.SetBlendShapeWeight(s.faceShape, 0f); });
                { if (On("settle")) try { Unsettle(s); } catch (System.Exception __ge) { Fail42("settle", __ge); } }
                Guard("surrender", () => { if (s.surrendered || s.behavior == Behavior.Surrender) ExitSurrender(s); });
                Guard("pry", () => { if (s.pryAnchor && c.ragdoll.ik != null) { c.ragdoll.ik.SetHandAnchor(s.prySide, null); c.ragdoll.ik.SetHandState(s.prySide, false, false); } s.pryAnchor = false; });
                if (s.meleeOff) SetMelee(s, true, 0f);
                ForgetSkin(c);
                RestoreBody(s);
                ToughenLimbs(s, false);
                { if (On("muscles")) try { RestoreMuscles(s); } catch (System.Exception __ge) { Fail42("muscles", __ge); } }
                { if (On("vary55")) try { VaryRelease55(s); } catch (System.Exception __ge) { Fail42("vary55", __ge); } }                               // 0.55: after the serum's own size reset
                Guard("unc57", () => { if (s.unc57 && c.brain != null) c.brain.isUnconscious = false; s.unc57 = false; });
                byCreature.Remove(c);
            }
            foreach (var go in s.boneMeshes) if (go != null) UnityEngine.Object.Destroy(go);
            foreach (var b in s.bruises) if (b.go != null) UnityEngine.Object.Destroy(b.go);
            s.bruises.Clear();
            if (s.guardL != null) UnityEngine.Object.Destroy(s.guardL.gameObject);
            if (s.guardR != null) UnityEngine.Object.Destroy(s.guardR.gameObject);
            s.guardL = s.guardR = null;
            if (s.reflexAnchorL != null) UnityEngine.Object.Destroy(s.reflexAnchorL.gameObject);
            if (s.reflexAnchorR != null) UnityEngine.Object.Destroy(s.reflexAnchorR.gameObject);
            s.reflexAnchorL = s.reflexAnchorR = null;
            s.boneMeshes.Clear();
            s.active = false; s.creature = null;
            s.gen54 = ++genSeq54;                                                         // 0.54: anything still holding this state sees it's not his any more
        }

        void ReleaseAll()
        {
            for (int i = 0; i < MaxTracked; i++) if (pool[i] != null && pool[i].active) Release(pool[i]);
            byCreature.Clear();
        }

        internal bool TryGet(Creature c, out NpcState s) { s = null; return c != null && byCreature.TryGetValue(c, out s); }

        // ---------------- events ----------------
        void OnContact(CollisionInstance hit, RagdollPart part)
        {
            if (!modEnabled || OrgansOnly || hit == null || part == null || part.ragdoll == null) return;
            { if (On("contact")) try { HandleContact(hit, part); } catch (System.Exception __ge) { Fail42("contact", __ge); } }
        }

        void OnCreatureDamaged(CollisionInstance hit, EventTime time)
        {
            if (!modEnabled || hit == null) return;
            if (time == EventTime.OnStart) { { if (On("gun60.start")) try { GunHitStart60(hit); } catch (System.Exception __ge) { Fail42("gun60.start", __ge); } } return; }      // 0.60: bullets don't push
            if (time != EventTime.OnEnd) return;
            if (OrgansOnly) { { if (On("organs")) try { OrganOnlyHit47(hit); } catch (System.Exception __ge) { Fail42("organs", __ge); } } return; }
            if (hitDepth11 > 1) return;                                                                // 1.1: a hit that causes a hit that causes a hit... ends here
            hitDepth11++;
            { if (On("hit")) try { HandleHit(hit); } catch (System.Exception __ge) { Fail42("hit", __ge); } }
            hitDepth11--;
        }

        void HandleHit(CollisionInstance hit)
        {
            var part = hit.damageStruct.hitRagdollPart;
            if (part == null || part.ragdoll == null) return;
            if (AlreadyShot78(hit)) return;                                                             // 0.78: Rage Engine counted that round itself
            var c = part.ragdoll.creature;
            if (hit != synth78 && hit.sourceCollider != null && hit.damageStruct.damageType == DamageType.Blunt && EnvironmentHit(hit)) return;   // 1.1: bumping into the floor, a wall or something lying about is not a wound
            using var step11 = new Step11("hit");
            lastHandled = hit;
            ClassifyHit34(hit);
            if (!TryGet(c, out var s)) return;
            { bool ig = false; { if (On("ignore47")) try { ig = Ignore47(s, hit); } catch (System.Exception __ge) { Fail42("ignore47", __ge); } } if (ig) return; }
            var t = part.type;
            HeadDeform.Block = false;
            float severity = HitSeverity(hit);
            { float sv = severity; { if (On("toughen")) try { sv = Toughen(s, hit, sv); } catch (System.Exception __ge) { Fail42("toughen", __ge); } } severity = sv; }
            bool gunHit = s.gunShot60 == Time.frameCount; if (!gunHit) { if (On("gun60.is")) try { gunHit = IsGunHit60(hit); } catch (System.Exception __ge) { Fail42("gun60.is", __ge); } }
            if (gunHit) { s.gunCalm60 = Time.time + 0.45f; s.gunHitAt76 = Time.time; { var srb94 = hit.sourceCollider != null ? hit.sourceCollider.attachedRigidbody : null; s.gunRound94 = srb94 != null ? srb94.GetInstanceID() : 0; } { if (On("gun61.after")) try { GunAfter61(s, part); } catch (System.Exception __ge) { Fail42("gun61.after", __ge); } } severity = Mathf.Min(severity, 1.25f); }   // 0.61: a bullet is a wound, not a bomb
            if (gunHit)                                                                       // 0.90: the first bullet wounds, it doesn't fold him up -
            {                                                                                 // each shot that follows (within a few seconds) lands harder
                if (Time.time > s.gunHitDecay90) s.gunHits90 = 0;
                s.gunHits90++; s.gunHitDecay90 = Time.time + 6f;
                if (!c.isKilled && HpFrac(c) > 0.3f) severity = Mathf.Min(severity, 0.45f + 0.3f * (s.gunHits90 - 1));
            }
            float push = gunHit ? Mathf.Min(severity, 0.5f) : Mathf.Min(severity, 3f);   // 0.79: nothing launches a man across the map                                  // 0.60: a bullet wounds, it doesn't shove
            { if (On("impactblood79")) try { ImpactBlood79(s, hit, part, severity, gunHit); } catch (System.Exception __ge) { Fail42("impactblood79", __ge); } }
            if (gunHit) { HeadDeform.Block = true; { if (On("bullet62")) try { BulletWound62(s, hit, part); } catch (System.Exception __ge) { Fail42("bullet62", __ge); } } }   // 0.62: a real bullet wound, no dents
            else { if (On("bleed62")) try { Bleed62(s, hit, part, false); } catch (System.Exception __ge) { Fail42("bleed62", __ge); } }
            if (gunHit) { if (On("shot95")) try { Shot95(s, part, hit.contactPoint, hit.impactVelocity.sqrMagnitude > 0.1f ? hit.impactVelocity.normalized : -hit.contactNormal); } catch (System.Exception __ge) { Fail42("shot95", __ge); } }   // 0.95: Euphoria gunshot reactions
            else { if (On("reactions")) try { ApplyImpactReaction(s, hit, part, t, push); } catch (System.Exception __ge) { Fail42("reactions", __ge); } }
            // 1.0: a bullet makes its own wound and its own reaction (above). The melee chain - bones breaking, muscles cut
            // through, pressure points, limbs shoved along - no longer runs on top of it: that folded legs and dropped men.
            if (!gunHit) { if (On("injuries")) try { ApplyInjuries(s, hit, part, t, severity); } catch (System.Exception __ge) { Fail42("injuries", __ge); } }
            if (!gunHit) { if (On("pressure")) try { PressureHit(s, part, hit.contactPoint, hit.damageStruct.damageType, severity); } catch (System.Exception __ge) { Fail42("pressure", __ge); } }
            if (!gunHit) { if (On("woundpaint")) try { PaintWound(s, hit, part, severity); } catch (System.Exception __ge) { Fail42("woundpaint", __ge); } }
            { if (On("toxin")) try { ToxinHit(s, hit, part); } catch (System.Exception __ge) { Fail42("toxin", __ge); } }
            { if (On("perk56")) try { Perk56(s, hit, part, t, severity); } catch (System.Exception __ge) { Fail42("perk56", __ge); } }
            { if (On("self57")) try { SelfHit57(s, hit, part, t, severity); } catch (System.Exception __ge) { Fail42("self57", __ge); } }
            { if (On("device")) try { DeviceHit(s, hit, part); } catch (System.Exception __ge) { Fail42("device", __ge); } }
            if (!gunHit) { if (On("gore25")) try { Gore25Hit(s, hit, part, t, severity); } catch (System.Exception __ge) { Fail42("gore25", __ge); } }
            if (!gunHit) { if (On("gore42")) try { Gore42Hit(s, hit, part, t, severity); } catch (System.Exception __ge) { Fail42("gore42", __ge); } }
            if (!gunHit) { if (On("bio43")) try { Bio43Hit(s, hit, part, t, severity); } catch (System.Exception __ge) { Fail42("bio43", __ge); } }
            if (!gunHit) { if (On("combat25")) try { Combat25Hit(s, hit, part, t, push); } catch (System.Exception __ge) { Fail42("combat25", __ge); } }
            if (!gunHit && !c.isKilled) { if (On("follow")) try { StartFollow(s, push); } catch (System.Exception __ge) { Fail42("follow", __ge); } }
            if (!gunHit) { if (On("wounds")) try { ApplyWounds(s, hit, part, t); } catch (System.Exception __ge) { Fail42("wounds", __ge); } }
            if (!gunHit) { if (On("director")) try { DirectReaction(s, hit, part, t, push); } catch (System.Exception __ge) { Fail42("director", __ge); } }
            s.rnasDirty = true;
            NoteHit(s, t);
            if (hit.damageStruct.damageType != DamageType.Blunt || severity > 1.2f) s.scarMask |= (int)t;
            { if (On("allies")) try { AlliesSeeHurt(s, severity); } catch (System.Exception __ge) { Fail42("allies", __ge); } }
            if (s.surrendered) { if (On("surrender")) try { SurrenderBetrayed(s); } catch (System.Exception __ge) { Fail42("surrender", __ge); } }
            if (!gunHit) { if (On("agony")) try { AgonyCheck(s, severity); } catch (System.Exception __ge) { Fail42("agony", __ge); } }
            { if (On("sound")) try { HitSound(s, hit, part); } catch (System.Exception __ge) { Fail42("sound", __ge); } }
            if (hit.damageStruct.damageType == DamageType.Blunt) { if (On("drunk")) try { AddDrunk(s, t, severity); } catch (System.Exception __ge) { Fail42("drunk", __ge); } }
            if (hit.damageStruct.damageType == DamageType.Blunt) { if (On("bruises")) try { AddBruise(s, part, hit.contactPoint, hit.contactNormal, severity); } catch (System.Exception __ge) { Fail42("bruises", __ge); } }
            if (hit.damageStruct.damageType == DamageType.Blunt && Has(t, RagdollPart.Type.Head)) { if (On("face")) try { FaceInjury(s, part, hit.contactPoint, severity); } catch (System.Exception __ge) { Fail42("face", __ge); } }
            if (hit.damageStruct.damageType == DamageType.Blunt) { if (On("vitals28")) try { Vitals28(s, hit, part, severity); } catch (System.Exception __ge) { Fail42("vitals28", __ge); } }
            if (hit.damageStruct.damageType == DamageType.Blunt) { { if (On("swell27")) try { Swell27(s, part, hit.contactPoint, severity); } catch (System.Exception __ge) { Fail42("swell27", __ge); } } { if (On("passout")) try { MaybePassOut(s, hit, severity); } catch (System.Exception __ge) { Fail42("passout", __ge); } } }
            if (hit.damageStruct.damageType == DamageType.Blunt && Has(t, RagdollPart.Type.Head)) { if (On("facecave")) try { FaceCave(s, part, hit.contactPoint, severity, hit); } catch (System.Exception __ge) { Fail42("facecave", __ge); } }
            if (hit.damageStruct.damageType == DamageType.Blunt && Has(t, RagdollPart.Type.Neck)) { if (On("neck")) try { NeckBlow(s, part, hit.contactPoint, severity); } catch (System.Exception __ge) { Fail42("neck", __ge); } }
            { if (On("trauma")) try { OnHurt(s, severity); } catch (System.Exception __ge) { Fail42("trauma", __ge); } }
            // a swung blunt weapon hard enough tears flesh (held-weapon momentum is ignored on contact - this is the path)
            float bdmg = hit.damageStruct.damage * BluntGoreScale(s);
            if (hit.damageStruct.damageType == DamageType.Blunt && Has(t, RagdollPart.Type.Head) && (bdmg < bluntGoreDamage || !fleshTearing))
            {
                Vector3 sdir = hit.impactVelocity.sqrMagnitude > 0.1f ? hit.impactVelocity.normalized : -hit.contactNormal;
                { if (On("skull")) try { SkullHit(s, hit, part, bdmg, sdir); } catch (System.Exception __ge) { Fail42("skull", __ge); } }
            }
            if (hit.damageStruct.damageType == DamageType.Blunt && bdmg >= bluntGoreDamage && fleshTearing)
                Guard("gore", () =>
                {
                    Vector3 dir = hit.impactVelocity.sqrMagnitude > 0.1f ? hit.impactVelocity.normalized : -hit.contactNormal;
                    if (Has(t, RagdollPart.Type.Head) && SkullHit(s, hit, part, bdmg, dir)) return;          // 0.22: skull integrity
                    TearFlesh(s, part, hit.contactPoint, dir, fleshTearForce * bdmg / bluntGoreDamage);
                });
            Log($"{c.name} hit {hit.damageStruct.damageType} part={t} dmg={hit.damageStruct.damage:0.0} push={hit.damageStruct.pushLevel} vel={hit.impactVelocity.magnitude:0.0} sev={severity:0.00} bal={s.balance:0.00}");
        }

        /// 0 = nothing .. ~1 a solid hit .. 3+ massive. Combines push level, damage and impact speed, so thrown objects count.
        static float HitSeverity(CollisionInstance hit)
        {
            float push = hit.damageStruct.pushLevel;
            float dmg = hit.damageStruct.damage;
            float vel = hit.impactVelocity.magnitude;
            return Mathf.Max(push * 0.8f, dmg / 15f, (vel - 1.5f) / 4f, 0.15f);
        }

        void OnCreatureKill(Creature victim, Player player, CollisionInstance hit, EventTime time)
        {
            if (!modEnabled || OrgansOnly || victim == null || victim.isPlayer) return;
            if (time == EventTime.OnEnd) { if (On("death")) try { HandleKill(victim, hit); } catch (System.Exception __ge) { Fail42("death", __ge); } }
        }

        void HandleKill(Creature victim, CollisionInstance hit)
        {
            TryGet(victim, out var dead);
            if (dead != null && !dead.dying) { bool turned = false; { if (On("rules27")) try { turned = DeathRules27(dead, victim, hit); } catch (System.Exception __ge) { Fail42("rules27", __ge); } } if (turned) return; }
            if (dead != null && dead.dying) { dead.dying = false; dead.finalKill = true; }            // second blow while dying: down now
            else if (dead != null && !dead.finalKill && !Tank(dead) && !HeavyPlayerBlow(hit) && !DeathsHandledElsewhere && !HeadOrNeckBlow(victim, hit)
                     && (TryAdrenaline(dead, hit) || TryDyingMoments(dead, hit))) return;

            if (dead != null)
            {
                // death voice comes from the game's own voice acting; add a body-fall thud
                var root = victim.ragdoll != null && victim.ragdoll.rootPart != null ? victim.ragdoll.rootPart.transform : victim.transform;
                Sfx.Play("NRE_BodyFall", root, 0.7f);
                { if (On("muscles")) try { RestoreMuscles(dead); } catch (System.Exception __ge) { Fail42("muscles", __ge); } }
                { if (On("wounds")) try { ReleaseClutch(dead); } catch (System.Exception __ge) { Fail42("wounds", __ge); } }
                dead.deathTime = Time.time;
            }
            { if (On("death")) try { OnFinalDeath(victim, dead); } catch (System.Exception __ge) { Fail42("death", __ge); } }
            { if (On("stim")) try { Emit(victim.transform.position + Vector3.up, 10f, Stim.Death, victim); } catch (System.Exception __ge) { Fail42("stim", __ge); } }
            if (awarenessEnabled) { if (On("awareness")) try { Witness(victim); } catch (System.Exception __ge) { Fail42("awareness", __ge); } }
        }

        /// Head or neck killing blow (decapitation, skull crush, throat): always instant, no revives.
        static bool HeadOrNeckBlow(Creature c, CollisionInstance hit)
        {
            var part = hit != null ? hit.damageStruct.hitRagdollPart : null;
            if (part != null && Has(part.type, RagdollPart.Type.Head | RagdollPart.Type.Neck)) return true;
            var rag = c.ragdoll;
            if (rag != null && rag.parts != null)
                foreach (var p in rag.parts) if (p != null && p.isSliced && Has(p.type, RagdollPart.Type.Head | RagdollPart.Type.Neck)) return true;
            return false;
        }

        void Witness(Creature victim)
        {
            int faction = victim.factionId;
            Vector3 pos = victim.transform.position;
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || s.creature == null || s.creature == victim || s.creature.isKilled || s.creature.factionId != faction) continue;
                if ((s.creature.transform.position - pos).sqrMagnitude > WitnessRadius * WitnessRadius) continue;
                // fighters, not cowards: seeing an ally die doesn't rock them physically
                // fighters, not cowards: no panic from seeing an ally die
            }
        }

        void OnLevelUnload(LevelData data, LevelData.Mode mode, EventTime time)
        {
            if (time == EventTime.OnStart) { { if (On("unload")) try { ReleaseAll(); } catch (System.Exception __ge) { Fail42("unload", __ge); } } { if (On("roster")) try { SaveRosterIfDirty(true); } catch (System.Exception __ge) { Fail42("roster", __ge); } } { if (On("unload54")) try { Unload54(); } catch (System.Exception __ge) { Fail42("unload54", __ge); } } }
        }

        // ---------------- shared helpers ----------------
        internal static Transform Mouth(Creature c)
        {
            if (c == null) return null;
            if (c.jaw != null) return c.jaw;
            var head = c.ragdoll != null ? c.ragdoll.headPart : null;
            return head != null ? head.transform : c.transform;
        }

        internal static RagdollHand Hand(Creature c, Side side) => side == Side.Left ? c.handLeft : c.handRight;
        internal static Side Other(Side s) => s == Side.Left ? Side.Right : Side.Left;

        internal const RagdollPart.Type LeftArmParts = RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand;
        internal const RagdollPart.Type RightArmParts = RagdollPart.Type.RightArm | RagdollPart.Type.RightHand;
        internal const RagdollPart.Type LeftLegParts = RagdollPart.Type.LeftLeg | RagdollPart.Type.LeftFoot;
        internal const RagdollPart.Type RightLegParts = RagdollPart.Type.RightLeg | RagdollPart.Type.RightFoot;
        internal const RagdollPart.Type ArmParts = LeftArmParts | RightArmParts;
        internal const RagdollPart.Type LegParts = LeftLegParts | RightLegParts;
        internal const RagdollPart.Type UpperBody = RagdollPart.Type.Head | RagdollPart.Type.Neck | RagdollPart.Type.Torso | ArmParts;
        internal const RagdollPart.Type WholeBody = UpperBody | LegParts;

        internal static bool Has(RagdollPart.Type mask, RagdollPart.Type bits) => (mask & bits) != 0;

        internal static RagdollPart.Type LimbOf(RagdollPart.Type t)
        {
            if (Has(t, LeftArmParts)) return LeftArmParts;
            if (Has(t, RightArmParts)) return RightArmParts;
            if (Has(t, LeftLegParts)) return LeftLegParts;
            if (Has(t, RightLegParts)) return RightLegParts;
            return 0;
        }
    }
}
