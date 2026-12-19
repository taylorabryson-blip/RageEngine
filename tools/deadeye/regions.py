"""Deadeye 0.34 - the West's own places on the Crystal Hunt map, written as catalog JSON:
  Native Canyon   - the game's canyon arena, home of the Natives (map tab "Native Lands", drawn on the Madlu map picture)
  Frontier Town   - the game's town square arena, home of the Frontier (map tab "The Frontier", drawn on the Khar-Tib map picture)
Each is a level (sandbox + Crystal Hunt wave assault), an enemy config whose arena waves are finite (NoLoop) Native / Frontier waves,
and a map region. Regions.cs adds the two levels to Crystal Hunt's list of arenas when the game starts.
Base level JSON comes from the game's own 1.4 catalog (BasSDK BuildStaging), copied and changed."""
import json, os, copy, sys
BAS = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/bassdk14/BuildStaging/Catalogs/Default/bas'
MOD = os.path.join(os.path.dirname(__file__), '..', '..', 'mod', 'Deadeye')

def dump(path, d):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    json.dump(d, open(path, 'w'), indent=2, ensure_ascii=False)

def group(container, n, prereq=-1, left=0, table='ScavengerAlertMelee', hp=1.0):
    return {"$type": "ThunderRoad.WaveData+Group, ThunderRoad", "reference": "Table", "referenceID": table, "overrideFaction": False, "factionID": 0,
            "overrideContainer": True, "overrideContainerID": container, "overrideBrain": False, "overrideBrainID": "", "overrideMaxMelee": False,
            "overrideMaxMeleeCount": 2, "groupHealthMultiplier": hp, "minMaxCount": {"x": n, "y": n}, "spawnPointIndex": -1,
            "prereqGroupIndex": prereq, "prereqMaxRemainingAlive": left}

def wave(id, title, groups, alive=4):
    return {"$type": "ThunderRoad.WaveData, ThunderRoad", "id": id, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard", "version": 2,
            "groupPath": "Deadeye", "category": "Dungeon Arena Room", "localizationId": "-", "title": title, "description": "", "loopBehavior": "NoLoop",
            "totalMaxAlive": alive, "alwaysAvailable": False, "waveSelectors": [], "factions": [{"$type": "ThunderRoad.WaveData+WaveFaction, ThunderRoad", "factionID": 4, "factionMaxAlive": 8}],
            "groups": groups, "modules": []}

N = lambda r: 'DeadeyeNative' + r
waves = {
  # the Natives: braves first, then the war party's specialists, the war chief comes when they thin out
  'Deadeye_Arena_Natives_Mixed': wave('Deadeye_Arena_Natives_Mixed', 'Native War Party', [group(N('Warrior'), 3), group(N('Eagle'), 2), group(N('Shaman'), 1, 1, 1), group(N('DogFighter'), 2, 0, 1), group(N('Chief'), 1, 3, 1, hp=1.3)]),
  'Deadeye_Arena_Natives_Melee': wave('Deadeye_Arena_Natives_Melee', 'Native Raid', [group(N('Warrior'), 4), group(N('DogFighter'), 2, 0, 2), group(N('Chief'), 1, 1, 1, hp=1.3)]),
  'Deadeye_Arena_Natives_Ranged': wave('Deadeye_Arena_Natives_Ranged', 'Eagle Eyes', [group(N('Eagle'), 3), group(N('EagleSpear'), 2), group(N('Shaman'), 1, 0, 1), group(N('Warrior'), 2, 1, 1)]),
  'Deadeye_Arena_Natives_End': wave('Deadeye_Arena_Natives_End', 'Dog Soldiers', [group(N('DogFighter'), 3), group(N('Shaman'), 1), group(N('Chief'), 1, 0, 1, hp=1.5)], 5),
  # the Frontier: plain outlaws first, then shotguns, then the law
  'Deadeye_Arena_Frontier_Mixed': wave('Deadeye_Arena_Frontier_Mixed', 'Outlaw Gang', [group('DeadeyeGunslinger', 3), group('DeadeyeGunslingerDouble', 2, 0, 1), group('DeadeyeGunslingerOfficer', 1, 1, 1)]),
  'Deadeye_Arena_Frontier_Melee': wave('Deadeye_Arena_Frontier_Melee', 'Scattergun', [group('DeadeyeGunslingerSawOff', 2), group('DeadeyeGunslingerCoach', 2), group('DeadeyeGunslinger', 2, 0, 1)]),
  'Deadeye_Arena_Frontier_Ranged': wave('Deadeye_Arena_Frontier_Ranged', 'Posse', [group('DeadeyeGunslinger', 4), group('DeadeyeGunslingerOfficer', 2, 0, 1)]),
  'Deadeye_Arena_Frontier_End': wave('Deadeye_Arena_Frontier_End', 'The Sheriff', [group('DeadeyeGunslinger', 3), group('DeadeyeGunslingerOfficer', 2, 0, 1, hp=1.3), group('DeadeyeGunslingerDouble', 2, 1, 1)], 5),
}
for k, w in waves.items(): dump(os.path.join(MOD, 'Waves', f'Wave_{k}.json'), w)

def enemy(id, name, icon, color, kind, patrol):
    a = lambda s: f'Deadeye_Arena_{kind}_{s}'
    return {"$type": "ThunderRoad.EnemyConfig, ThunderRoad", "id": id, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard", "version": 0,
            "groupPath": "Deadeye", "iconAddress": icon, "customIconColor": False, "iconColor": {"r": 1.0, "g": 1.0, "b": 1.0, "a": 1.0}, "color": color,
            "name": name, "nameLocalizationId": None, "descriptionsByLevelId": [],
            "patrolMixId": patrol, "patrolMeleeId": patrol, "patrolRangedId": patrol, "alertMixId": patrol, "alertMeleeId": patrol, "alertRangedId": patrol,
            "rareMixId": patrol, "rareMeleeId": patrol, "rareRangedId": patrol,
            "mixedStd": a('Mixed'), "meleeOnlyStd": a('Melee'), "meleeFocusedStd": a('Melee'), "rangedFocusedStd": a('Ranged'),
            "mixedArena": a('Mixed'), "meleeOnlyArena": a('Melee'), "meleeFocusedArena": a('Mixed'), "rangedFocusedArena": a('Ranged'),
            "mixedEnd": a('End'), "meleeOnlyEnd": a('End'), "meleeFocusedEnd": a('End'), "rangedFocusedEnd": a('End')}
dump(os.path.join(MOD, 'EnemyConfigs', 'EnemyConfig_DeadeyeNatives.json'), enemy('DeadeyeNatives', 'The Natives', 'Bas.Icon.EnemyConfig.Wildfolk', {"r": 0.62, "g": 0.24, "b": 0.12, "a": 1.0}, 'Natives', 'ScavengerAlertMix'))
dump(os.path.join(MOD, 'EnemyConfigs', 'EnemyConfig_DeadeyeFrontier.json'), enemy('DeadeyeFrontier', 'The Frontier', 'Bas.Icon.EnemyConfig.Outlaws', {"r": 0.55, "g": 0.42, "b": 0.24, "a": 1.0}, 'Frontier', 'ScavengerAlertMix'))

def region(id, name, tex, icon, color, order):
    return {"$type": "ThunderRoad.MapData, ThunderRoad", "id": id, "sensitiveContent": "None", "sensitiveFilterBehaviour": "Discard", "version": 0, "groupPath": None,
            "worldmapPrefabAddress": "Bas.Image.Map.Default", "worldmapTextureAddress": tex, "worldmapLocalisationId": name,
            "bookmarkIconAddress": icon, "bookmarkColor": color, "iconColor": {"r": 1.0, "g": 1.0, "b": 1.0, "a": 1.0}, "order": order}
dump(os.path.join(MOD, 'MapData', 'MapData_DeadeyeNatives.json'), region('DeadeyeNatives', 'Native Lands', 'Bas.Worldmap.Madlu', 'Bas.Icon.Location.Madlu', {"r": 0.62, "g": 0.24, "b": 0.12, "a": 1.0}, 7))
dump(os.path.join(MOD, 'MapData', 'MapData_DeadeyeFrontier.json'), region('DeadeyeFrontier', 'The Frontier', 'Bas.Worldmap.KharTib', 'Bas.Icon.Location.KharTib', {"r": 0.55, "g": 0.42, "b": 0.24, "a": 1.0}, 8))

def level(base, id, name, desc, mapId, index, music):
    d = copy.deepcopy(json.load(open(os.path.join(BAS, 'Levels', f'Level_{base}.json'))))
    d['id'] = id; d['name'] = name; d['description'] = desc; d['descriptionLocalizationId'] = None; d['groupPath'] = 'Deadeye'
    d['worldMapId'] = mapId; d['mapLocationIndex'] = index; d['showInLevelSelection'] = True; d['showOnMap'] = True
    if d.get('sceneVariants'):
        for v in d['sceneVariants']: v['nameLocalizationId'] = None; v['descriptionLocalizationId'] = None
    keep = []
    for m in d['modes']:
        if m['name'] in ('Sandbox', 'WaveAssault'):
            for mod in m['modules']:
                if 'LevelModuleMusic' in mod['$type']: mod['dynamicMusic'] = music
            keep.append(m)
    d['modes'] = keep
    return d
dump(os.path.join(MOD, 'Levels', 'Level_DeadeyeNativeCanyon.json'), level('Canyon', 'DeadeyeNativeCanyon', 'Native Canyon',
     "Native land: a canyon the braves hold, with a river far below. Warriors, eagle eyed warriors, dog fighters, shamans and their war chief fight here. Deadeye mod.", 'DeadeyeNatives', 96, 'MusicArenaCanyon'))
dump(os.path.join(MOD, 'Levels', 'Level_DeadeyeFrontierTown.json'), level('Market', 'DeadeyeFrontierTown', 'Frontier Town',
     "A frontier town's square, run by outlaws. Gunslingers, shotguns, lawmen and bounty hunters. Deadeye mod.", 'DeadeyeFrontier', 16, 'MusicArenaKharTib'))
print('ok', len(waves), 'waves')
