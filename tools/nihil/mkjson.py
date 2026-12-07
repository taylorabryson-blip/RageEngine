# Builds Nihil Force's catalog JSON from the game's own 1.4 JSON (base_*.json, from the BasSDK):
#  - Spells/Spell_Nihil.json       the spell (the vanilla Gravity spell with its forces off; every effect id is kept
#                                  valid, Nihil hides the vanilla visuals at runtime and draws its own)
#  - SkillTrees/SkillTree_NihilForce.json   a skill tree of its own, the same way Deadeye's tree works on Nomad
#  - Items/Item_Crystal_CrystalNihilT1.json a black crystal core that unlocks it
#  - Containers/...                         a Crystal Hunt starting kit with the Nihil crystal
import json, os, copy
here = os.path.dirname(os.path.abspath(__file__))
out = os.path.join(here, '..', '..', 'mod', 'Nihil')
def load(n): return json.load(open(os.path.join(here, n), encoding='utf-8-sig'))
def save(rel, obj):
    p = os.path.join(out, rel); os.makedirs(os.path.dirname(p), exist_ok=True)
    json.dump(obj, open(p, 'w', encoding='utf-8'), indent=2)
def col(r, g, b, a=1.0): return {"r": r, "g": g, "b": b, "a": a}

TREE, CRYSTAL = "NihilForce", "CrystalNihilT1"

# ---------------------------------------------------------------- the spell
s = load('base_spell_gravity.json')
s.update({
    "id": "Nihil", "groupPath": "Nihil Force",
    # forces off: no push, no slam, no imbue, no throw (all effect ids stay valid vanilla ids)
    "pushMaxForce": 0.0, "pushForceOnPlayer": 0.0, "upwardsForceLerpOnPlayer": 0.0, "playerLocomotionDeactivate": 0.0,
    "pushLevel": {"x": 0.0, "y": 0.0}, "minChargeToPushCreature": 99.0, "pushStatusForce": 0.0, "pushStatusExtension": 0.0,
    "staffSlamMinForce": 0.0, "staffSlamMaxForce": 0.0, "allowEnemySelfSlam": False,
    "gripCastStatusDuration": 0.0, "imbueEnabled": False, "allowThrow": False,
    "modules": [],
    "chargeSpeedPerSkill": 0.0,
    # its own tree, always the first (and only) skill in it
    "wheelDisplayName": "Nihil Force", "skillTreeDisplayName": "Nihil Force",
    "castDescription": "LEFT hand (your risen) - up: raise a body / swap places with a risen / call one from your pool; down: Rally; out: Sacrifice; in: Frenzy. RIGHT hand (the darkness) - up: raise a body; left: black flame; right: dust; down: Shadow Step. Hold it toward someone: it pulls them in and holds them (it eats their spell first; hold it on a risen to store it). Hold it open toward incoming spells to eat them. Both hands charged, yank back: drag whoever you look at to you. Palm to your eyes: Void Sight. Both hands together - slam down: Domain, left: Void Ball, right: Reap, up: Eclipse, keep charging: the Deity.",
    "description": "The power of nothing. LEFT hand (your risen) - up: raise a body / swap places with a risen / call one from your pool; down: Rally; out: Sacrifice; in: Frenzy. RIGHT hand (the darkness) - up: raise a body; left: black flame; right: dust; down: Shadow Step. Hold it toward someone: it pulls them in and holds them (it eats their spell first; hold it on a risen to store it). Hold it open toward incoming spells to eat them. Both hands charged, yank back: drag whoever you look at to you. Palm to your eyes: Void Sight. Both hands together - slam down: Domain, left: Void Ball, right: Reap, up: Eclipse, keep charging: the Deity.",
    "imbueDescription": "", "slamDescription": "",
    "primarySkillTreeId": TREE, "secondarySkillTreeId": "", "tier": 0, "isTierBlocker": True,
    "showInTree": True, "hideInSkillMenu": False, "isDefaultSkill": False, "requiredSkills": [],
    "videoAddress": "", "canSpawnAsReward": True,
})
save('Spells/Spell_Nihil.json', s)

# ---------------------------------------------------------------- the tree (black)
BLACK, EMIT = col(0.03, 0.03, 0.035), col(0.25, 0.25, 0.27)
t = load('base_tree.json')
t.update({"id": TREE, "localizationGroupID": None, "displayName": "Nihil Force",
          "description": "The power of nothing. LEFT hand (your risen) - up: raise a body / swap places with a risen / call one from your pool; down: Rally; out: Sacrifice; in: Frenzy. RIGHT hand (the darkness) - up: raise a body; left: black flame; right: dust; down: Shadow Step. Hold it toward someone: it pulls them in and holds them (it eats their spell first; hold it on a risen to store it). Hold it open toward incoming spells to eat them. Both hands charged, yank back: drag whoever you look at to you. Palm to your eyes: Void Sight. Both hands together - slam down: Domain, left: Void Ball, right: Reap, up: Eclipse, keep charging: the Deity.",
          "maxTier": 0, "showInInfuser": True, "color": BLACK, "emissionColor": EMIT, "crystalItemId": CRYSTAL,
          "tierBlockers": ["Nihil"]})
save('SkillTrees/SkillTree_NihilForce.json', t)

# ---------------------------------------------------------------- the crystal (black, grey glints)
c = load('base_crystal_t1.json')
c.update({"id": CRYSTAL, "groupPath": "Nihil Force", "localizationId": None,
          "displayName": "Nihil Crystal Core", "description": "A crystal core holding nothing at all. Absorb it to learn Nihil Force.", "author": "Rage Engine"})
for m in c["modules"]:
    if m.get("$type", "").startswith("ThunderRoad.ItemModuleCrystal"):
        m.update({"treeName": TREE, "overrideCrystalColors": True,
                  "baseColor": col(0.01, 0.01, 0.012), "internalColor": col(0.05, 0.05, 0.055), "animatedColor": col(0.35, 0.35, 0.37),
                  "emissionColor": EMIT, "linkVfxColor": col(0.4, 0.4, 0.42), "mergeVfxColor": col(0.4, 0.4, 0.42),
                  "higherTierCrystalId": ""})
save('Items/Item_Crystal_%s.json' % CRYSTAL, c)

# ---------------------------------------------------------------- Crystal Hunt starting kit: the Body kit with the Nihil crystal
kit = load('base_container.json')
kit.update({"id": "CrystalHuntStartingEquipmentNihil", "displayName": "Nihil Force starting equipment", "description": "The Nihil crystal core."})
contents = []
for x in kit["containerContents"]:
    x = copy.deepcopy(x)
    if x.get("referenceID") == "CrystalBodyT1": x["referenceID"] = CRYSTAL
    if "mergeKey" in x: x["mergeKey"] = "nf" + x["mergeKey"][2:]
    contents.append(x)
kit["containerContents"] = contents
save('Containers/Container_CrystalHuntStartingEquipmentNihil.json', kit)
print("ok: spell, tree, crystal, kit")
