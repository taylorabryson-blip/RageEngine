# Builds the Nihil spell from the game's own 1.4 Gravity spell JSON (base_spell_gravity.json, from the BasSDK).
# The spell keeps the Gravity class (a class the game is known to load), but every vanilla effect and force is
# switched off: Nihil Force draws its own look and does its own work from the C# script while the spell is charging.
import json, os
here = os.path.dirname(os.path.abspath(__file__))
out = os.path.join(here, '..', '..', 'mod', 'Nihil', 'Spells')
os.makedirs(out, exist_ok=True)
s = json.load(open(os.path.join(here, 'base_spell_gravity.json'), encoding='utf-8-sig'))

s.update({
    "id": "Nihil", "groupPath": "Nihil Force",
    # no vanilla push, bubble, slam, imbue or throw
    "pushMaxForce": 0.0, "pushForceOnPlayer": 0.0, "upwardsForceLerpOnPlayer": 0.0, "playerLocomotionDeactivate": 0.0,
    "pushLevel": {"x": 0.0, "y": 0.0}, "minChargeToPushCreature": 99.0, "pushStatusForce": 0.0, "pushStatusExtension": 0.0,
    "pushEffectId": "", "dualPushEffectId": "", "pushStatusEffectId": "",
    "imbueHitEffectId": "", "imbueHitItemEffectId": "", "imbueHitRagdollEffectId": "", "imbueStatusEffectId": "",
    "staffSlamStatusEffectId": "", "staffSlamPlayerEffect": "", "staffSlamMinForce": 0.0, "staffSlamMaxForce": 0.0,
    "modules": [],
    # Nihil's orb is drawn by the mod, so the vanilla gravity orb, sparks and flourishes are off
    "chargeEffectId": "", "readyEffectId": "", "readyMinorEffectId": "", "fingerEffectId": "", "dotEffectId": "",
    "allowThrow": False, "throwEffectId": "", "allowSpray": False,
    "gripCastEffectId": "", "gripCastStatusEffectId": "", "gripCastStatusDuration": 0.0,
    "imbueEnabled": False, "imbueBladeEffectId": "", "imbueCrystalEffectId": "", "imbueNaaEffectId": "", "imbueTransferEffectId": "",
    "staffSlamCollisionEffectId": "", "allowEnemySelfSlam": False,
    "chargeSpeed": 0.9, "chargeSpeedPerSkill": 0.0, "chargeMinHaptic": 0.02, "chargeMaxHaptic": 0.12,
    # the wheel and the book: always yours, never in a skill tree, never sold or dropped
    "wheelDisplayName": "Nihil Force", "hasOrder": True, "order": 90, "Order": 90,
    "aiCastType": "CastSimple", "aiCastMaxDistance": 0.0,
    "castDescription": "Hold it near someone and the void drinks them in. Swipe up: the dead rise for you. Left: black flame. Right: dust. Down: send your risen. Palm to your eyes: Void Sight.",
    "imbueDescription": "", "slamDescription": "",
    "skillTreeDisplayName": "Nihil Force", "description": "The power of nothing.",
    "primarySkillTreeId": "", "secondarySkillTreeId": "", "isTierBlocker": False, "isDefaultSkill": True,
    "showInTree": False, "hideInSkillMenu": True, "canSpawnAsReward": False, "allowInRouletteMode": False,
    "combatSkill": False, "requiredSkills": [], "tier": 0, "videoAddress": "", "costOverride": 0,
})
json.dump(s, open(os.path.join(out, 'Spell_Nihil.json'), 'w', encoding='utf-8'), indent=2)
print('wrote Spell_Nihil.json')
