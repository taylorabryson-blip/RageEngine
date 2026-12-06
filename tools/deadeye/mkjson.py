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
    ("DeadeyeCore", 0, True, [], "Deadeye", "Use your slow-mo to enter Deadeye: the world goes dark, enemies light up, and you move faster than the world around you. Turn your hand over to see the Deadeye core on the back of it.", "PrecisionFocus"),
    ("DeadeyeColdBlood", 0, False, ["DeadeyeCore"], "Cold Blood", "Kills and critical hits refill your Deadeye core.", "CombatFocus"),
    ("DeadeyeMarked", 1, True, ["DeadeyeCore"], "Marked", "In Deadeye, lethal spots show in red and injury spots in yellow. Hits on them are critical: red ones kill, yellow ones cripple and disarm.", "FocusedReflexes"),
    ("DeadeyeSteadyHand", 1, False, ["DeadeyeMarked"], "Steady Hand", "Your Deadeye core lasts half again as long.", "RangedExpertise"),
    ("DeadeyeMastery", 2, True, ["DeadeyeMarked"], "Mastery", "In Deadeye, aim at a lit spot, hold the spell button and pull the trigger to mark it (holding a gun, just press the spell button). Aim at nothing lit and you mark the spot itself (a wall, a crystal). Anything you throw flies to your next mark. Holding a gun, your bullets fly to your marks and one trigger pull covers any marks they missed.", "HomingRedirection"),
    ("DeadeyeQuickDraw", 1, False, ["DeadeyeMarked"], "Quick Draw", "Draw a gun from one of your holsters and Deadeye starts by itself for 3 seconds. Needs a quarter of your core.", "PrecisionFocus"),
    ("DeadeyeLockdown", 2, False, ["DeadeyeMastery"], "Lockdown", "Something you throw that takes down its mark swaps straight to your next mark, up to three times.", "HomingRedirection"),
    ("DeadeyeSixthSense", 0, False, ["DeadeyeCore"], "Sixth Sense", "In Deadeye you see enemies through walls, and anyone about to attack you pulses white.", "CombatFocus"),
    ("DeadeyeDeadCalm", 1, False, ["DeadeyeMarked"], "Dead Calm", "In Deadeye, hits you take drain your core first: each hit is cut by three quarters while the core can pay for it.", "FocusedReflexes"),
    ("DeadeyeExecutioner", 2, False, ["DeadeyeMastery"], "Executioner", "Up to 12 marks instead of 8, and every kill on a marked enemy gives core back.", "RangedExpertise"),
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

# Crystal Hunt starter kit: the game's Body kit with the Deadeye crystal and a pouch of throwing daggers
kit = load('base_container.json')
kit.update({"id": "CrystalHuntStartingEquipmentDeadeye", "displayName": "Deadeye starting equipment", "description": "Deadeye crystal core and throwing daggers."})
contents = []
for x in kit["containerContents"]:
    x = copy.deepcopy(x)
    if x.get("referenceID") == "CrystalBodyT1": x["referenceID"] = "CrystalDeadeyeT1"
    if "mergeKey" in x: x["mergeKey"] = "de" + x["mergeKey"][2:]
    contents.append(x)
def inv(ref, q, key): return {"$type": "ThunderRoad.ItemContent, ThunderRoad", "quantity": q, "state": None, "customDataList": None, "mergeKey": key, "referenceID": ref}
contents.append(inv("DaggerQuiver", 1, "de0a0001"))
contents.append(inv("ThrowablesDagger", 6, "de0a0002"))
kit["containerContents"] = contents
save('Containers/Container_CrystalHuntStartingEquipmentDeadeye.json', kit)
print("kit ok")

# (the Crystal Hunt game mode is NOT overridden: a full copy broke Crystal Hunt in 0.5; the kit is added at runtime)
