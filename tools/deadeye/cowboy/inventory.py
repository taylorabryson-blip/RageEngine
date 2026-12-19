import UnityPy, sys
env=UnityPy.load(sys.argv[1])
def gname(tr):
    try: return tr.read().m_GameObject.read().m_Name
    except Exception: return '?'
def path(tr):
    n=[]; t=tr.read()
    while t is not None:
        n.append(t.m_GameObject.read().m_Name)
        t=t.m_Father.read() if t.m_Father and t.m_Father.path_id else None
    return '/'.join(reversed(n))
for o in env.objects:
    if o.type.name!='SkinnedMeshRenderer': continue
    r=o.read(); go=r.m_GameObject.read()
    m=r.m_Mesh.read() if r.m_Mesh.path_id else None
    mats=[]
    for mp in r.m_Materials:
        if not mp.path_id: continue
        mt=mp.read(); tex=[]
        for k,v in mt.m_SavedProperties.m_TexEnvs:
            if v.m_Texture.path_id: tex.append(f"{k}={v.m_Texture.read().m_Name}")
        mats.append(f"{mt.m_Name}{{{','.join(tex)}}}")
    tr=o.assets_file  # unused
    root=path(go.m_Transform)
    print(f"{root} | mesh={m.m_Name if m else None} bones={len(r.m_Bones)} | {' ; '.join(mats)}")
