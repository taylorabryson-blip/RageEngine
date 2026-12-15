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
             "description": "Slow the world and see it like a gunslinger. The further you go, the slower the world gets and the faster your gun fires. Your Deadeye core starts at 3 segments; every tier you master adds 4.",
             "maxTier": 3, "showInInfuser": True, "costMultiplier": 0.5, "color": RED, "emissionColor": EMIT, "crystalItemId": "CrystalDeadeyeT1",
             "tierBlockers": ["DeadeyeCore", "DeadeyeMastery", "DeadeyeGunslingerSkill", None]})
save('SkillTrees/SkillTree_Deadeye.json', tree)

skills = [
    # tier 1
    ("DeadeyeCore", 0, True, [], "Outlaw Precision", "Your slow-mo becomes Deadeye: the world slows and darkens, enemies light up. Aim any weapon at an enemy and Deadeye marks him for you - each mark costs core, and you can hold 3 marks (+3 for every tier after). Passive: glowing spots on the head and the heart (red = always fatal).", "PrecisionFocus"),
    # tier 2
    ("DeadeyeMastery", 1, True, ["DeadeyeCore"], "Deadeye", "Manual marking: aim anywhere - with a gun, a knife or anything in your hand - and press the spell button to mark that exact spot: an eye, a foot, a bottle. Anything you shoot or throw flies to your next mark. Passive: every vital spot glows - red always kills, orange might, yellow only injures. Instinct Chain: every marked hit in one Deadeye rings a climbing bell, and from the third on hands back a little core.", "HomingRedirection"),
    ("DeadeyeCountRounds", 0, False, ["DeadeyeCore"], "Count Your Rounds", "Bring a gun up close and look at it: the rounds left in it show beside it.", "RangedExpertise"),
    ("DeadeyeColdBlood", 0, False, ["DeadeyeCore"], "Cold Blood", "Every kill and every critical hit puts Deadeye back into your core.", "FocusCharge"),
    ("DeadeyeIronNerves", 1, False, ["DeadeyeMastery"], "Iron Nerves", "In Deadeye you take 40% less damage.", "Juggernaut"),
    ("DeadeyeSteadyHand", 1, False, ["DeadeyeMastery"], "Steady Hand", "Marks cost half as much core.", "PrecisionFocus"),
    # tier 3
    ("DeadeyeGunslingerSkill", 2, True, ["DeadeyeMastery"], "Gunslinger", "Drawing from the holster is faster, and anything - even a heavy weapon - can be held and swung in one hand, so you can dual wield with anything. Passive - Anatomical Sight: you see the organs themselves, not just glowing spots.", "DiveStrike"),
    ("DeadeyeSlowAndSteady", 2, False, ["DeadeyeGunslingerSkill"], "Slow and Steady", "Your core drains 30% slower in Deadeye.", "FocusedReflexes"),
    ("DeadeyeEagleEyes", 1, False, ["DeadeyeMastery"], "Eagle Eyes", "In Deadeye, items around you are outlined, even through walls: red for anything you can throw or fight with, rose gold for healing, food, valuables and treasure chests.", "FocusedReflexes"),
    # tier 4
    ("DeadeyeOneManStandDown", 2, False, ["DeadeyeGunslingerSkill"], "One Man Stand Down", "Full mastery: in Deadeye you move like butter - nearly your full speed while everyone else crawls - and marking, firing and the fan of shots are all faster.", "RipAndTear"),
    ("DeadeyeHuntersSight", 1, False, ["DeadeyeMastery"], "Adaptive Eyesight", "In Deadeye you sense men through walls when they're close: red - he's after you, yellow - he's on guard, white - he's calm. Your reach grows with mastery (15 m, 22 m, 30 m).", "RangedExpertise"),
    ("DeadeyeEyeForAnEye", 1, False, ["DeadeyeMastery"], "Eye for an Eye", "Headshots ring a bell and pour Deadeye back into your core.", "PrecisionFocus"),
    ("DeadeyePerfectTiming", 1, False, ["DeadeyeMastery"], "Perfect Timing", "When a man is about to shoot you, Deadeye kicks in for a moment so you can answer first (if your core has enough). Can be switched off in Extras.", "FocusedReflexes"),
    ("DeadeyeFasterReactions", 2, False, ["DeadeyeGunslingerSkill"], "Faster Reactions", "Your core refills three times as fast between fights. With Starts on its own turned on, Deadeye also kicks in when something is thrown or shot at you.", "FocusCharge"),
    ("DeadeyeDirtAndGrit", 2, False, ["DeadeyeGunslingerSkill"], "Dirt and Grit", "40% more health, and when you're nearly dead your core fills right up (once every 45 seconds).", "Juggernaut"),
]
skdir = os.path.join(out, 'Skills')
if os.path.isdir(skdir):
    for f in os.listdir(skdir): os.remove(os.path.join(skdir, f))   # old skills are replaced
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
         3: ("Great Deadeye Crystal Core", "A great crystal core holding a hunter's Deadeye."),
         4: ("Legendary Deadeye Crystal Core", "A legendary crystal core holding a gunslinger's Deadeye.")}
for t in (1, 2, 3):
    c = load('base_crystal_t%d.json' % min(t, 3))
    c.update({"id": "CrystalDeadeyeT%d" % t, "groupPath": "Deadeye", "localizationId": None,
              "displayName": names[t][0], "description": names[t][1], "author": "Rage Engine"})
    if t == 4: c["tier"] = 4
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
contents.append(inv("DeadeyeSnakeOil", 1, "de0a0012"))                                     # and a bottle of Snake Oil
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
    ("Deadeye_Frontier", "6The Frontier", "It never stops: outlaws, lawmen and bounty hunters, revolvers and shotguns, and now and then a notorious man by name.", "Loop", 5,
     [group("ScavengerAlertMelee", (3, 3), "DeadeyeGunslinger"), group("ScavengerAlertMelee", (1, 1), "DeadeyeGunslingerCoach", -1, 0, "BrainVYRifle"),
      group("SoldierAlertMelee", (2, 2), "DeadeyeGunslingerOfficer", 0, 2), group("ScavengerAlertMelee", (1, 1), "DeadeyeGunslingerDouble", 1, 2, "BrainVYRifle"),
      group("ScavengerAlertMelee", (1, 1), "DeadeyeGunslingerSawOff", 2, 2, "BrainVYRifle")]),
    ("Deadeye_Sheriff", "4The Sheriff", "His deputies first. Then the sheriff himself.", "NoLoop", 4,
     [group("SoldierAlertMelee", (4, 4), "DeadeyeGunslingerOfficer"), group("SoldierAlertMelee", (1, 1), "DeadeyeGunslingerOfficer", 0, 0)]),
]
for wid, title, desc, loop, maxAlive, groups in waves:
    save('Waves/Wave_%s.json' % wid, {"$type": "ThunderRoad.WaveData, ThunderRoad", "id": wid, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard",
         "version": 2, "category": "The Frontier", "localizationId": None, "title": title, "description": desc, "loopBehavior": loop,
         "totalMaxAlive": maxAlive, "alwaysAvailable": False, "waveSelectors": SELECTORS,
         "factions": [{"$type": "ThunderRoad.WaveData+WaveFaction, ThunderRoad", "factionID": 4, "factionHealthMultiplier": 1.0, "factionMaxAlive": maxAlive}],
         "groups": groups, "groupPath": "Sandbox"})
print("waves ok")

# ---------------------------------------------------------------- The Natives (Natives.cs gives each brave his role, look, war cries)
# Tribal wear from the game's own Wildfolk outfits; weapons on the hips and back. With Maurerlmao's Native Americans mod installed,
# warriors and dog fighters are handed its tomahawks and knives at runtime.
def tbl(ref, key, holder): return {"$type": "ThunderRoad.TableContent, ThunderRoad", "quantity": 1, "state": {"$type": "ThunderRoad.ContentStateHolder, ThunderRoad", "holderName": holder}, "customDataList": None, "mergeKey": key, "referenceID": ref}
def loot(tid, ids):
    save('LootTables/LootTable_%s.json' % tid, {"$type": "ThunderRoad.LootTable, ThunderRoad", "id": tid, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard",
         "version": 1, "groupPath": "Deadeye/Natives", "levelledDrops": [{"$type": "ThunderRoad.LootTable+DropLevel, ThunderRoad", "dropLevel": 0, "drops": [
            {"$type": "ThunderRoad.LootTable+Drop, ThunderRoad", "referenceID": i, "reference": "Item", "randMode": "ItemCount", "minMaxRand": {"x": 1.0, "y": 1.0}, "probabilityWeight": 1.0} for i in ids]}]})
loot("DeadeyeNativeMelee", ["AxeShortHatchet", "AxeShortCommon", "DaggerSkinning", "DaggerCommon", "AxeShortHatchet"])
loot("DeadeyeNativeKnife", ["DaggerSkinning", "DaggerCommon"])
loot("DeadeyeNativeSpear", ["SpearArrowhead", "SpearJavelin", "SpearBoar"])
# every brave's hair and beard drawn from all of the game's hair sets (the runtime keeps only the sets this game has)
def hairtbl(tid, refs):
    save('LootTables/LootTable_%s.json' % tid, {"$type": "ThunderRoad.LootTable, ThunderRoad", "id": tid, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard",
         "version": 1, "groupPath": "Deadeye/Natives", "levelledDrops": [{"$type": "ThunderRoad.LootTable+DropLevel, ThunderRoad", "dropLevel": 0, "drops": [
            {"$type": "ThunderRoad.LootTable+Drop, ThunderRoad", "referenceID": r, "reference": "Table", "randMode": "ItemCount", "minMaxRand": {"x": 1.0, "y": 1.0}, "probabilityWeight": w} for r, w in refs]}]})
hairtbl("DeadeyeNativeHair", [("HairsTribal", 3.0), ("HairsScavenger", 1.0), ("HairsSoldier", 1.0), ("HairsMercenary", 1.0), ("HairsCivilian", 1.0), ("HairsEradian", 1.0), ("HairsOutlaw", 1.0), ("HairsBandit", 1.0)])
hairtbl("DeadeyeNativeBeard", [("BeardsTribal", 3.0), ("BeardsScavenger", 1.0), ("BeardsSoldier", 1.0), ("BeardsMercenary", 1.0), ("BeardsCivilian", 1.0), ("BeardsOutlaw", 1.0)])
hair = [wornT("DeadeyeNativeHair", "de0c0001"), wornT("DeadeyeNativeBeard", "de0c0002")]
warrior_wear = [worn("ApparelGladiatorHeadband", "de0c0010"), worn("ApparelGladiatorJacket", "de0c0011"), worn("ApparelGladiatorBoots", "de0c0012")]
native = {
    "DeadeyeNativeWarrior":   [tbl("DeadeyeNativeMelee", "de0c0100", "HipsRight"), tbl("DeadeyeNativeKnife", "de0c0101", "HipsLeft")] + warrior_wear + hair,
    "DeadeyeNativeEagle":     [tbl("WeaponTribalBow", "de0c0110", "BackLeft"), hip("QuiverSmallNPC", "de0c0111", "BackRight"),
                               tbl("DeadeyeNativeMelee", "de0c0112", "HipsRight"), tbl("DeadeyeNativeKnife", "de0c0113", "HipsLeft")] + warrior_wear + hair,
    "DeadeyeNativeEagleSpear":[tbl("DeadeyeNativeSpear", "de0c0120", "BackRight"), tbl("DeadeyeNativeKnife", "de0c0121", "HipsLeft"),
                               tbl("DeadeyeNativeMelee", "de0c0122", "HipsRight")] + warrior_wear + hair,
    "DeadeyeNativeShaman":    [tbl("WeaponTribalBow", "de0c0130", "BackLeft"), hip("QuiverSmallNPC", "de0c0131", "BackRight"),
                               tbl("DeadeyeNativeKnife", "de0c0132", "HipsRight"), tbl("DeadeyeNativeKnife", "de0c0133", "HipsLeft"),
                               worn("ApparelDruidHeadband", "de0c0134"), worn("ApparelDruidTorso", "de0c0135"), worn("ApparelDruidShirt", "de0c0136"),
                               worn("ApparelDruidHandL", "de0c0137"), worn("ApparelDruidHandR", "de0c0138"), worn("ApparelDruidLegs", "de0c0139"), worn("ApparelDruidFeet", "de0c013a")] + hair,
    "DeadeyeNativeChief":     [tbl("DeadeyeNativeSpear", "de0c0140", "BackRight"), tbl("WeaponTribalBow", "de0c0141", "BackLeft"),
                               hip("AxeShortWar", "de0c0142", "HipsRight"), tbl("DeadeyeNativeKnife", "de0c0143", "HipsLeft"),
                               worn("ApparelGladiatorHeadband", "de0c0144"), worn("ApparelGladiatorJacket", "de0c0145"), worn("ApparelGladiatorShoulderR", "de0c0146"),
                               wornT("GladiatorHandR", "de0c0147"), worn("ApparelDruidHandL", "de0c0148"), worn("ApparelGladiatorBoots", "de0c0149")] + hair,
    "DeadeyeNativeDogFighter":[tbl("WeaponTribalBerserker", "de0c0150", "BackRight"), tbl("WeaponTribalBerserker", "de0c0151", "BackLeft"),
                               tbl("DeadeyeNativeMelee", "de0c0152", "HipsRight"), tbl("DeadeyeNativeKnife", "de0c0153", "HipsLeft"),
                               worn("ApparelGladiatorHeadband", "de0c0154"), wornT("GladiatorHandR", "de0c0155"), wornT("GladiatorHandL", "de0c0156"),
                               worn("ApparelGladiatorShoulderR", "de0c0157"), worn("ApparelGladiatorBoots", "de0c0158")] + hair,
}
for cid, contents in native.items():
    save('Containers/Container_%s.json' % cid, {"$type": "ThunderRoad.ContainerData, ThunderRoad", "id": cid, "sensitiveContent": "None",
         "sensitiveFilterBehaviour": "Discard", "version": 1, "groupPath": "Deadeye/Natives", "displayName": cid, "description": "Deadeye Native brave",
         "containerContents": contents})
def ngroup(n, container, prereq=-1, left=0): return group("ScavengerAlertMelee", n, container, prereq, left, None) | {"overrideBrain": False, "overrideBrainID": None}
native_waves = [
    ("Deadeye_NativeRaid", "1Raid", "A raiding party: warriors with tomahawks and knives, an eagle eyed archer behind them.", "NoLoop", 4,
     [ngroup((3, 3), "DeadeyeNativeWarrior"), ngroup((1, 1), "DeadeyeNativeEagle"), ngroup((2, 2), "DeadeyeNativeDogFighter", 0, 1)]),
    ("Deadeye_NativeWarParty", "2War Party", "Warriors, eagle eyed warriors and a shaman with poisoned arrows. When they thin out, the War Chief comes.", "Loop", 5,
     [ngroup((2, 2), "DeadeyeNativeWarrior"), ngroup((1, 1), "DeadeyeNativeEagle"), ngroup((1, 1), "DeadeyeNativeEagleSpear"),
      ngroup((1, 1), "DeadeyeNativeShaman", 0, 2), ngroup((2, 2), "DeadeyeNativeDogFighter", 0, 2), ngroup((1, 1), "DeadeyeNativeChief", 1, 2)]),
    ("Deadeye_NativeDogSoldiers", "3Dog Fighters", "The fiercest of them: dog fighters with axes and rifles. They don't fall back.", "NoLoop", 4,
     [ngroup((3, 3), "DeadeyeNativeDogFighter"), ngroup((2, 2), "DeadeyeNativeDogFighter", 0, 1), ngroup((1, 1), "DeadeyeNativeChief", 1, 1)]),
    ("Deadeye_FrontierVsNatives", "4Frontier vs Natives", "Outlaws and a Native war party collide - and both of them want you dead too.", "Loop", 8,
     [group("ScavengerAlertMelee", (3, 3), "DeadeyeGunslinger"), group("ScavengerAlertMelee", (1, 1), "DeadeyeGunslingerCoach", -1, 0, "BrainVYRifle"),
      ngroup((3, 3), "DeadeyeNativeWarrior"), ngroup((1, 1), "DeadeyeNativeEagle"), ngroup((1, 1), "DeadeyeNativeShaman", 2, 1),
      group("SoldierAlertMelee", (1, 1), "DeadeyeGunslingerOfficer", 0, 1), ngroup((1, 1), "DeadeyeNativeChief", 2, 1)]),
]
for wid, title, desc, loop, maxAlive, groups in native_waves:
    save('Waves/Wave_%s.json' % wid, {"$type": "ThunderRoad.WaveData, ThunderRoad", "id": wid, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard",
         "version": 2, "category": "The Natives", "localizationId": None, "title": title, "description": desc, "loopBehavior": loop,
         "totalMaxAlive": maxAlive, "alwaysAvailable": False, "waveSelectors": SELECTORS,
         "factions": [{"$type": "ThunderRoad.WaveData+WaveFaction, ThunderRoad", "factionID": 4, "factionHealthMultiplier": 1.0, "factionMaxAlive": maxAlive}],
         "groups": groups, "groupPath": "Sandbox"})
print("natives ok")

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

# ---------------------------------------------------------------- the user's cowboy hat and boots (wearable; meshes from the Unity step)
# Written to tools/deadeye/wardrobe_items/: the Unity workflow copies them into the mod together with the bundle, never before.
stage = os.path.join(here, 'wardrobe_items'); os.makedirs(stage, exist_ok=True)
for part, base, name, desc, cat in [("Head", "BaronHat", "Cowboy Hat", "A worn cattleman hat with a studded band.", "Leather"),
                                    ("Feet", "ApparelCivilianBoots", "Cowboy Boots", "Old tooled-leather cowboy boots with pointed toes.", "Leather")]:
    d = load('base_wardrobe_%s.json' % base)
    d.update({"id": "DeadeyeCowboy" + part, "localizationId": None, "displayName": name, "description": desc, "author": "Deadeye",
              "groupPath": "Deadeye/Cowboy", "category": cat, "prefabAddress": "Deadeye.Item.Cowboy." + part, "iconAddress": None, "value": 80.0, "tier": 1})
    for m in d["modules"]:
        if m.get("$type", "").startswith("ThunderRoad.ItemModuleWardrobe"):
            m["wardrobes"] = [{"$type": "ThunderRoad.ItemModuleWardrobe+CreatureWardrobe, ThunderRoad", "creatureName": w,
                               "wardrobeDataAddress": "Deadeye.Wardrobe.%s.Cowboy.%s" % (w, part), "runtimeBlendshapeActivators": None} for w in ("HumanMale", "HumanFemale")]
            m["isMetal"] = False
    open(os.path.join(stage, 'Item_Wardrobe_DeadeyeCowboy%s.json' % part), 'w').write(json.dumps(d, indent=2))
print("cowboy armor items staged")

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

# ------------------------------------------------------------------ Snake Oil (its model ships in the Deadeye bundle; the drinking is in Abilities.cs)
# Written to props/ until the bundle exists, so the game never looks for a model that isn't there.
so = load('base/Item_Potion_PotionHealth.json')
so.update({"id": "DeadeyeSnakeOil", "localizationId": None, "displayName": "Snake Oil",
           "description": "Dr. Harlan Holloway's Gunslinger's Tonic. Drink it to refill your Deadeye core. On a full core it pours in a yellow bonus bar on top, for a minute.",
           "author": "Deadeye", "groupPath": "Deadeye", "value": 50.0, "tier": 1, "prefabAddress": "Deadeye.Item.SnakeOil", "iconAddress": None, "closeUpIconAddress": ""})
so["modules"] = [m for m in so["modules"] if "ItemModulePotion" not in m["$type"]]
p = os.path.join(here, 'props', 'Item_DeadeyeSnakeOil.json'); json.dump(so, open(p, 'w', encoding='utf-8'), indent=2)
# Until the bundle is built, Snake Oil ships in the game's own tonic bottle (its potion still works), so it's in the game now.
# When the bundle is built, the workflow copies the props/ version over this one and the bottle becomes Deadeye's own.
standin = load('base/Item_Potion_PotionHealth.json')
standin.update({k: so[k] for k in ("id", "localizationId", "displayName", "description", "author", "groupPath", "value", "tier")})
save('Items/Item_DeadeyeSnakeOil.json', standin)
print("snake oil json ok (held in tools/deadeye/props until the bundle is built)")

# ------------------------------------------------------------------ western clothes for the gunslingers (Wild West Armor Pack, by Skele / Drags & foltz)
# Deadeye's own loot tables in the current game format, pointing at the pack's items. The pack's own tables are pre-1.0 and load
# empty. If the pack isn't installed, Deadeye removes these at runtime (StarterKit.Western) and the gunslingers keep their clothes.
import hashlib
def mk(s): return hashlib.md5(s.encode()).hexdigest()[:8]
def table(tid, entries):
    drops = []
    for ref, rid, w in entries:
        drops.append({"$type": "ThunderRoad.LootTable+Drop, ThunderRoad", "mergeKey": mk(tid + rid), "referenceID": rid, "reference": ref,
                      "randMode": "ItemCount", "minMaxRand": {"x": 1.0, "y": 1.0}, "probabilityWeight": w, "customData": None})
    save('LootTables/LootTable_%s.json' % tid, {"$type": "ThunderRoad.LootTable, ThunderRoad", "id": tid, "sensitiveContent": "None",
         "sensitiveFilterBehaviour": "Discard", "version": 1, "groupPath": "Deadeye/Western",
         "levelledDrops": [{"$type": "ThunderRoad.LootTable+DropLevel, ThunderRoad", "dropLevel": 0, "drops": drops}]})
I = lambda ids, w=1.0: [("Item", i, w) for i in ids]
hats = ['ApparelCattlemanHat.White.White', 'ApparelCattlemanHat.Buckskin.Black', 'ApparelCattlemanHat.Buckskin.Red', 'ApparelCattlemanHat.Red', 'ApparelCattlemanHat.White.Red', 'ApparelCattlemanHat.White.Black', 'ApparelCattlemanHat.Brown.Black', 'ApparelCattlemanHat.Brown.Red', 'ApparelCattlemanHat.Brown.White', 'ApparelCattlemanHat.Black', 'ApparelCattlemanHat.White']
shirts = ['ApparelCattlemanShirt.Brown', 'ApparelCattlemanShirt.White', 'ApparelCattlemanShirt.BlueSquares', 'ApparelCattlemanShirt.Blue', 'ApparelCattlemanShirt.GreenSquares', 'ApparelCattlemanShirt.Red', 'ApparelCattlemanShirt.RedSquares', 'ApparelCattlemanShirt.YellowSquares', 'ApparelCattlemanShirt.Green', 'ApparelCattlemanShirt.Orange', 'ApparelCattlemanShirt.Black']
coats = ['ApparelCattlemanCoat.Black', 'ApparelCattlemanCoat.LightBrown', 'ApparelCattlemanCoat.DarkBrown', 'ApparelCattlemanCoat.Grey']
ponchos = ['ApparelCattlemanPoncho.MWNN', 'ApparelCattlemanPoncho.RedPattern', 'ApparelCattlemanPoncho.BrownStripes', 'ApparelCattlemanPoncho.RedBlackPattern']
pants = ['ApparelCattlemanPants', 'ApparelCattlemanPants.White', 'ApparelCattlemanPants.Jeans', 'ApparelCattlemanPants.Grey']
bandanas = ['ApparelCattlemanBandana.Red', 'ApparelCattlemanBandana.Orange', 'ApparelCattlemanBandana.Green', 'ApparelCattlemanBandana.White', 'ApparelCattlemanBandana.Blue', 'ApparelCattlemanBandana.Black']
moustaches = ['CattlemanMoustache.%d' % i for i in range(1, 9)]
tdir = os.path.join(out, 'LootTables')
if os.path.isdir(tdir):
    for f in os.listdir(tdir):
        if f.startswith('LootTable_DeadeyeWest'): os.remove(os.path.join(tdir, f))
table('DeadeyeWestHats', I(hats))
table('DeadeyeWestShirts', I(shirts))
table('DeadeyeWestOuter', I(coats, 1.0) + I(ponchos, 0.7))
table('DeadeyeWestPants', I(pants))
table('DeadeyeWestBandanas', I(bandanas))
table('DeadeyeWestBandolier', I(['ApparelCattlemanBandolier.Right', 'ApparelCattlemanBandolier.Left']))
table('DeadeyeWestFace', I(moustaches, 1.0) + [("Table", "BeardsScavenger", 4.0)])
WEST = ['DeadeyeWestHats', 'DeadeyeWestShirts', 'DeadeyeWestOuter', 'DeadeyeWestPants', 'DeadeyeWestBandanas', 'DeadeyeWestBandolier', 'DeadeyeWestFace']
WEST_ITEMS = ['ApparelCattlemanBelt', 'ApparelCattlemanShoes']
for f in sorted(os.listdir(os.path.join(out, 'Containers'))):
    if not f.startswith('Container_DeadeyeGunslinger'): continue
    p = os.path.join(out, 'Containers', f); c = json.load(open(p, encoding='utf-8-sig'))
    cc = [x for x in c['containerContents'] if not (x.get('referenceID') or '').startswith(('DeadeyeWest', 'ApparelCattleman'))]
    officer = 'Officer' in f
    for t in WEST:
        if officer and t in ('DeadeyeWestBandanas', 'DeadeyeWestBandolier'): continue          # the sheriff: hat, shirt, coat, moustache
        cc.append({"$type": "ThunderRoad.TableContent, ThunderRoad", "quantity": 1, "state": None, "customDataList": [], "mergeKey": mk(f + t), "referenceID": t})
    for it in WEST_ITEMS:
        cc.append({"$type": "ThunderRoad.ItemContent, ThunderRoad", "quantity": 1, "state": None, "customDataList": [], "mergeKey": mk(f + it), "referenceID": it})
    c['containerContents'] = cc
    json.dump(c, open(p, 'w', encoding='utf-8'), indent=2)
print("western clothes added to the gunslingers")
