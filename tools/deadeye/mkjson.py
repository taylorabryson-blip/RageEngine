# Builds the Deadeye skill tree, skills and crystals from the game's own 1.4 JSON (base_*.json, from the BasSDK).
import json, os, copy
here = os.path.dirname(os.path.abspath(__file__))
out = os.path.join(here, '..', '..', 'mod', 'Deadeye')
def load(n): return json.load(open(os.path.join(here, n), encoding='utf-8-sig'))
def save(rel, obj):
    p = os.path.join(out, rel); os.makedirs(os.path.dirname(p), exist_ok=True)
    json.dump(obj, open(p, 'w', encoding='utf-8'), indent=2)
def col(r, g, b, a=1.0): return {"r": r, "g": g, "b": b, "a": a}

RED, EMIT = col(0.72, 0.06, 0.04), col(4.2, 0.55, 0.18)

tree = load('base_tree.json')
tree.update({"id": "Deadeye", "localizationGroupID": None, "displayName": "Deadeye",
             "description": "Slow the world and see it like a hunter. Enemies light up, their lethal and weak spots show, and at Mastery everything you throw or shoot finds its mark.",
             "maxTier": 3, "showInInfuser": True, "costMultiplier": 0.5, "color": RED, "emissionColor": EMIT, "crystalItemId": "CrystalDeadeyeT1",
             "tierBlockers": ["DeadeyeCore", "DeadeyeMarked", "DeadeyeMastery", None]})
save('SkillTrees/SkillTree_Deadeye.json', tree)

skills = [
    ("DeadeyeCore", 0, True, [], "Deadeye", "Use your slow-mo to enter Deadeye: the world goes dark, enemies light up, and you move faster than the world around you. The Deadeye core sits on your wrist next to your health.", "PrecisionFocus"),
    ("DeadeyeColdBlood", 0, False, ["DeadeyeCore"], "Cold Blood", "Kills and critical hits refill your Deadeye core.", "CombatFocus"),
    ("DeadeyeQuickDraw", 1, False, ["DeadeyeCore"], "Quick Draw", "Draw a weapon with an enemy in sight and Deadeye kicks in on its own - no slow-mo button. It stays on while the weapon is in your hand; put it back in the holster (or let it go) and Deadeye ends. Uses the Deadeye core.", "DiveStrike"),
    ("DeadeyeMarked", 1, True, ["DeadeyeCore"], "Marked", "In Deadeye, the vital points show as glowing red spots - brain, eyes, throat, heart, lungs, liver, stomach, kidneys - and arms and legs glow yellow. Hits on a vital point are critical; arms and legs cripple and disarm.", "FocusedReflexes"),
    ("DeadeyeSteadyHand", 1, False, ["DeadeyeMarked"], "Steady Hand", "Your Deadeye core lasts half again as long.", "RangedExpertise"),
    ("DeadeyeIronNerves", 0, False, ["DeadeyeCore"], "Iron Nerves", "While you're in Deadeye, you take 40% less damage.", "Juggernaut"),
    ("DeadeyeSecondWind", 1, False, ["DeadeyeCore"], "Deep Breath", "Your Deadeye core refills twice as fast when you're out of Deadeye.", "FocusCharge"),
    ("DeadeyeExecutioner", 2, False, ["DeadeyeMastery"], "Executioner", "In Deadeye, a hit on a red vital spot kills outright.", "RipAndTear"),
    ("DeadeyeMastery", 2, True, ["DeadeyeMarked"], "Mastery", "In Deadeye, aim anywhere - an eye, a throat, a foot, a wall, a bottle - hold the spell button and pull the trigger to mark that exact spot (holding a gun, press the spell button). Anything you throw or shoot flies to your next mark; holding a gun, one trigger pull covers every mark.", "HomingRedirection"),
]
base = load('base_skill.json')
for sid, tier, blocker, req, name, desc, icon in skills:
    s = {k: v for k, v in base.items() if k not in ("radius", "minimumVelocity", "velocityThreatAngle", "noOwnerIsThreat")}
    s.update({"$type": "Deadeye.DeadeyeSkill, Deadeye", "id": sid, "tier": tier, "skillTreeDisplayName": name, "description": desc,
              "videoAddress": "", "imageAddress": "",
              "buttonEnabledIconAddress": "Bas.Ui.SkillTree.Icons[Body_ButtonColor]", "buttonDisabledIconAddress": "Bas.Ui.SkillTree.Icons[Body_Button]",
              "orbIconAddress": "Bas.Ui.SkillTree.Icons[%s]" % icon, "primarySkillTreeId": "Deadeye", "secondarySkillTreeId": "",
              "isTierBlocker": blocker, "requiredSkills": req, "canSpawnAsReward": True, "combatSkill": False})
    save('Skills/Skill_%s.json' % sid, s)

names = {1: ("Small Deadeye Crystal Core", "A small crystal core holding a hunter's Deadeye."),
         2: ("Deadeye Crystal Core", "A crystal core holding a hunter's Deadeye."),
         3: ("Great Deadeye Crystal Core", "A great crystal core holding a hunter's Deadeye.")}
for t in (1, 2, 3):
    c = load('base_crystal_t%d.json' % t)
    c.update({"id": "CrystalDeadeyeT%d" % t, "groupPath": "Deadeye", "localizationId": None,
              "displayName": names[t][0], "description": names[t][1], "author": "Rage Engine"})
    for m in c["modules"]:
        if m.get("$type", "").startswith("ThunderRoad.ItemModuleCrystal"):
            m.update({"treeName": "Deadeye", "overrideCrystalColors": True,
                      "baseColor": col(0.32, 0.03, 0.02), "internalColor": col(0.9, 0.18, 0.05), "animatedColor": col(1.0, 0.45, 0.1),
                      "emissionColor": EMIT, "linkVfxColor": col(1.0, 0.25, 0.08), "mergeVfxColor": col(1.0, 0.3, 0.1),
                      "higherTierCrystalId": "CrystalDeadeyeT%d" % (t + 1) if t < 3 else ""})
    save('Items/Item_Crystal_CrystalDeadeyeT%d.json' % t, c)
print("ok")

# Crystal Hunt starter kit: the game's Body kit with the Deadeye crystal and Slow Time (in Crystal Hunt slow-mo normally comes
# with the Mind tree; Deadeye needs it). The Colt revolver is added at runtime when that mod is installed.
kit = load('base_container.json')
kit.update({"id": "CrystalHuntStartingEquipmentDeadeye", "displayName": "Deadeye starting equipment", "description": "Start with Deadeye learned, the Deadeye crystal core."})
contents = []
for x in kit["containerContents"]:
    x = copy.deepcopy(x)
    if x.get("referenceID") == "CrystalBodyT1": x["referenceID"] = "CrystalDeadeyeT1"
    if "mergeKey" in x: x["mergeKey"] = "de" + x["mergeKey"][2:]
    contents.append(x)
def inv(ref, q, key): return {"$type": "ThunderRoad.ItemContent, ThunderRoad", "quantity": q, "state": None, "customDataList": None, "mergeKey": key, "referenceID": ref}
contents.append({"$type": "ThunderRoad.SpellContent, ThunderRoad", "mergeKey": "de0a0010", "referenceID": "SlowTime"})
contents.append({"$type": "ThunderRoad.SkillContent, ThunderRoad", "mergeKey": "de0a0011", "referenceID": "DeadeyeCore"})   # you start with Deadeye
kit["containerContents"] = contents
save('Containers/Container_CrystalHuntStartingEquipmentDeadeye.json', kit)
print("kit ok")

# (the Crystal Hunt game mode is NOT overridden: a full copy broke Crystal Hunt in 0.5; the kit is added at runtime)

# ---------------------------------------------------------------- Gunslinger waves
# NPCs: western clothes, a revolver on the right hip (the Colt Police .38 is swapped in at load time - Deadeye finds it by its
# model - with a common dagger as the fallback), and vyvince1997's pistol brain (VYFireableNPC jsons) so they draw and shoot.
def worn(ref, key): return {"$type": "ThunderRoad.ItemContent, ThunderRoad", "quantity": 1, "state": {"$type": "ThunderRoad.ContentStateWorn, ThunderRoad"}, "customDataList": None, "mergeKey": key, "referenceID": ref}
def wornT(ref, key): return {"$type": "ThunderRoad.TableContent, ThunderRoad", "quantity": 1, "state": {"$type": "ThunderRoad.ContentStateWorn, ThunderRoad"}, "customDataList": None, "mergeKey": key, "referenceID": ref}
def hip(ref, key, holder="HipsRight"): return {"$type": "ThunderRoad.ItemContent, ThunderRoad", "quantity": 1, "state": {"$type": "ThunderRoad.ContentStateHolder, ThunderRoad", "holderName": holder}, "customDataList": None, "mergeKey": key, "referenceID": ref}
GUN_SLOT = "de0b0001"     # the runtime swaps this item for the Colt
outfits = {
    "DeadeyeGunslinger": [worn("ApparelCivilianChest", "de0b0010"), worn("ApparelRuggedTrousers", "de0b0011"), worn("ApparelCivilianBoots", "de0b0012"),
                          worn("ApparelSentaraBandana", "de0b0013"), worn("ApparelCivilianHandR", "de0b0014"), worn("ApparelCivilianHandL", "de0b0015"),
                          wornT("HairsScavenger", "de0b0016"), wornT("BeardsScavenger", "de0b0017")],
    "DeadeyeGunslingerOfficer": [worn("ApparelOfficerChest", "de0b0020"), worn("ApparelOfficerLegs", "de0b0021"), worn("ApparelOfficerBoots", "de0b0022"),
                          worn("ApparelOfficerHandR", "de0b0023"), worn("ApparelOfficerHandL", "de0b0024"),
                          wornT("HairsSoldier", "de0b0025"), wornT("BeardsSoldier", "de0b0026")],
}
# shotgunners: same western clothes, a shotgun on the back (swapped in at load time from vyvince1997's Shotgun Pack),
# a short sword as the fallback when the pack isn't installed
SHOTGUN_SLOT = "de0b0002"
for gun in ("Coach", "Double", "SawOff"):
    outfits["DeadeyeGunslinger" + gun] = outfits["DeadeyeGunslinger"]
def gear(cid):
    if cid in ("DeadeyeGunslingerCoach", "DeadeyeGunslingerDouble", "DeadeyeGunslingerSawOff"):
        return [hip("SwordShortCommon", SHOTGUN_SLOT, "BackRight")]
    return [hip("DaggerCommon", GUN_SLOT)]
for cid, clothes in outfits.items():
    save('Containers/Container_%s.json' % cid, {"$type": "ThunderRoad.ContainerData, ThunderRoad", "id": cid, "sensitiveContent": "None",
         "sensitiveFilterBehaviour": "Discard", "version": 1, "groupPath": "Deadeye/Gunslingers", "displayName": cid, "description": "Deadeye gunslinger",
         "containerContents": gear(cid) + clothes})

def group(table, n, container, prereq=-1, left=0, brain="BrainVYPistols"):
    return {"$type": "ThunderRoad.WaveData+Group, ThunderRoad", "reference": "Table", "referenceID": table, "overrideFaction": False, "factionID": 0,
            "overrideContainer": True, "overrideContainerID": container, "overrideBrain": True, "overrideBrainID": brain,
            "overrideMaxMelee": False, "overrideMaxMeleeCount": 2, "groupHealthMultiplier": 1.0, "minMaxCount": {"x": n[0], "y": n[1]},
            "spawnPointIndex": -1, "prereqGroupIndex": prereq, "prereqMaxRemainingAlive": left}
SELECTORS = ["DeadeyeWestern", "Arena", "Ruins", "Market", "Canyon", "Citadel"]
waves = [
    ("Deadeye_Showdown", "1Showdown", "High noon. One gunslinger, one of you.", "NoLoop", 1,
     [group("SoldierAlertMelee", (1, 1), "DeadeyeGunslingerOfficer")]),
    ("Deadeye_Posse", "2Posse", "A posse rides in: three guns, then three more, one of them with a coach gun.", "NoLoop", 3,
     [group("ScavengerAlertMelee", (3, 3), "DeadeyeGunslinger"), group("ScavengerAlertMelee", (2, 2), "DeadeyeGunslinger", 0, 1),
      group("ScavengerAlertMelee", (1, 1), "DeadeyeGunslingerCoach", 0, 1, "BrainVYRifle")]),
    ("Deadeye_Outlaws", "3Outlaws", "Outlaws keep coming: revolvers and shotguns. Never more than four at once.", "Loop", 4,
     [group("ScavengerAlertMelee", (3, 3), "DeadeyeGunslinger"), group("ScavengerAlertMelee", (1, 1), "DeadeyeGunslingerDouble", -1, 0, "BrainVYRifle"),
      group("SoldierAlertMelee", (1, 1), "DeadeyeGunslingerOfficer", 0, 2), group("ScavengerAlertMelee", (1, 1), "DeadeyeGunslingerSawOff", 0, 2, "BrainVYRifle")]),
    ("Deadeye_Scattergun", "5Scattergun", "A gang of shotgunners. Get close or get Deadeye.", "NoLoop", 3,
     [group("ScavengerAlertMelee", (2, 2), "DeadeyeGunslingerCoach", -1, 0, "BrainVYRifle"), group("ScavengerAlertMelee", (2, 2), "DeadeyeGunslingerDouble", 0, 1, "BrainVYRifle"),
      group("ScavengerAlertMelee", (2, 2), "DeadeyeGunslingerSawOff", 1, 1, "BrainVYRifle")]),
    ("Deadeye_Sheriff", "4The Sheriff", "His deputies first. Then the sheriff himself.", "NoLoop", 4,
     [group("SoldierAlertMelee", (4, 4), "DeadeyeGunslingerOfficer"), group("SoldierAlertMelee", (1, 1), "DeadeyeGunslingerOfficer", 0, 0)]),
]
for wid, title, desc, loop, maxAlive, groups in waves:
    save('Waves/Wave_%s.json' % wid, {"$type": "ThunderRoad.WaveData, ThunderRoad", "id": wid, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard",
         "version": 2, "category": "Gunslingers", "localizationId": None, "title": title, "description": desc, "loopBehavior": loop,
         "totalMaxAlive": maxAlive, "alwaysAvailable": False, "waveSelectors": SELECTORS,
         "factions": [{"$type": "ThunderRoad.WaveData+WaveFaction, ThunderRoad", "factionID": 4, "factionHealthMultiplier": 1.0, "factionMaxAlive": maxAlive}],
         "groups": groups, "groupPath": "Sandbox"})
print("waves ok")

# ---------------------------------------------------------------- Gunslinger outfit items (the meshes/wardrobes come from the Unity build)
OUTFIT = [("Torso", "ApparelCivilianChest", "Gunslinger Shirt & Vest", "A linen shirt with rolled sleeves, a worn suede vest and a red bandana.", "Clothes"),
          ("Legs", "ApparelCivilianLegs", "Gunslinger Trousers & Gun Belt", "Work trousers under a gun belt with a star buckle and a holster on the right hip.", "Clothes"),
          ("Feet", "ApparelCivilianBoots", "Gunslinger Boots", "Pointed-toe riding boots.", "Leather"),
          ("Head", "BaronHat", "Gunslinger Hat", "A creased cattleman hat with a curled brim.", "Leather")]
for part, base, name, desc, cat in OUTFIT:
    d = load('base_wardrobe_%s.json' % base)
    d.update({"id": "DeadeyeGunslinger" + part, "localizationId": None, "displayName": name, "description": desc, "author": "Deadeye",
              "groupPath": "Deadeye/Gunslinger", "category": cat, "prefabAddress": "Deadeye.Item.Gunslinger." + part, "iconAddress": None, "value": 60.0, "tier": 1})
    for m in d["modules"]:
        if m.get("$type", "").startswith("ThunderRoad.ItemModuleWardrobe"):
            m["wardrobes"] = [{"$type": "ThunderRoad.ItemModuleWardrobe+CreatureWardrobe, ThunderRoad", "creatureName": w,
                               "wardrobeDataAddress": "Deadeye.Wardrobe.%s.Gunslinger.%s" % (w, part), "runtimeBlendshapeActivators": None} for w in ("HumanMale", "HumanFemale")]
            m["isMetal"] = False
    save('Items/Item_Wardrobe_DeadeyeGunslinger%s.json' % part, d)
print("outfit items ok")

# ---------------------------------------------------------------- smarter gunslinger brains
# Deadeye's own copies of vyvince1997's gun brains, retuned: they spot and hear you from further (the town is long),
# share a target faster, keep strafing between shots, take a beat to aim instead of spraying, look for a firing position
# with a clear line, side-step, and get up quicker. Shotgunners push in close; pistoleers keep their distance.
def tune(src, bid, close, shoot_radius):
    d = load(src)
    d["id"] = bid
    for m in d["modules"]:
        t = m["$type"].split(",")[0].split(".")[-1]
        if t == "BrainModuleMove":
            m.update({"strafeMinDelay": 0.6, "strafeMaxDelay": 1.8, "tooCloseDistance": close, "runDistance": 6.0, "locomotionRunSpeedMultiplier": 1.6})
        elif t == "BrainModuleBow":
            m.update({"aimTime": 0.35, "maxShootAngle": 1.5, "aimMoveSpeed": 14.0, "turnSpeed": 1.6, "aimHitDropDelay": 0.25})
        elif t == "BrainModuleDetection":
            m.update({"hearMaxDistance": 35.0, "acquireSharedTargetDelay": 1.0, "alertednessDecreaseDelay": 4.0})
        elif t == "BrainModuleSightable":
            m.update({"sightDetectionMaxDistance": 45.0, "sightMaxDistance": 60.0, "shootPositionMinRadius": shoot_radius, "shootPositionCircleSteps": 20})
        elif t == "BrainModuleDefense":
            m.update({"sideDodgeEnabled": True, "dodgeSpeed": 1.0})
        elif t == "BrainModuleHitReaction":
            m.update({"recoverySpeed": 1.3})
        elif t == "BrainModuleSpeak":
            m.update({"randomSpeakCombatChance": 0.12, "randomSpeakDelay": 6.0})
    save("Brains/Brain_%s.json" % bid.replace("Brain", "", 1), d)
tune("base/Brain_VYPistols.json", "BrainDeadeyeGunslinger", 6.0, 10)
tune("base/Brain_VYRifle.json", "BrainDeadeyeShotgunner", 2.5, 4)

# every gunslinger wave is endless
import glob as _g
for f in _g.glob(os.path.join(out, "Waves", "Wave_Deadeye_*.json")):
    w = json.load(open(f))
    w["loopBehavior"] = "LoopSeamless"
    for g in w["groups"]:
        if g.get("overrideBrainID") == "BrainVYPistols": g["overrideBrainID"] = "BrainDeadeyeGunslinger"
        if g.get("overrideBrainID") == "BrainVYRifle": g["overrideBrainID"] = "BrainDeadeyeShotgunner"
    json.dump(w, open(f, "w"), indent=2)
print("brains + endless waves ok")
