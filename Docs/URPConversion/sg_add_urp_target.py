import json, re, sys, uuid, copy

def load(path):
    raw = open(path, encoding="utf8", newline="").read()
    nl = "\r\n" if "\r\n" in raw else "\n"
    text = raw.replace("\r\n", "\n")
    objs = [json.loads(s) for s in re.split(r'\n\n(?=\{)', text.strip())]
    return objs, nl

def save(path, objs, nl):
    body = "\n\n".join(json.dumps(o, indent=4, ensure_ascii=False) for o in objs) + "\n\n"
    open(path, "w", encoding="utf8", newline="").write(body.replace("\n", nl))

def nid():
    return uuid.uuid4().hex

def by_type(objs, suffix):
    return [o for o in objs if o["m_Type"].endswith(suffix)]

def graph(objs):
    return by_type(objs, ".GraphData")[0]

def urp_target(sub_id, data_ids, surface=0, alpha_mode=0, render_face=2, alpha_clip=False, ztest=4, override=False):
    return {"m_SGVersion": 1, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget", "m_ObjectId": nid(),
            "m_Datas": [{"m_Id": i} for i in data_ids], "m_ActiveSubTarget": {"m_Id": sub_id},
            "m_AllowMaterialOverride": override, "m_SurfaceType": surface, "m_ZTestMode": ztest, "m_ZWriteControl": 0,
            "m_AlphaMode": alpha_mode, "m_RenderFace": render_face, "m_AlphaClip": alpha_clip, "m_CastShadows": True,
            "m_ReceiveShadows": True, "m_DisableTint": False, "m_AdditionalMotionVectorMode": 0, "m_AlembicMotionVectors": False,
            "m_SupportsLODCrossFade": False, "m_CustomEditorGUI": "", "m_SupportVFX": False}

HD_BLEND_TO_URP = {0: 0, 1: 2, 4: 1}

def add_urp_target(path):
    objs, nl = load(path)
    g = graph(objs)
    ids = {o["m_ObjectId"]: o for o in objs}
    active = [ids[t["m_Id"]] for t in g["m_ActiveTargets"]]
    if any(t["m_Type"].endswith("UniversalTarget") for t in active):
        return "skip (already has UniversalTarget)"
    hd = [t for t in active if t["m_Type"].endswith("HDTarget")][0]
    hd_sub = ids[hd["m_ActiveSubTarget"]["m_Id"]]["m_Type"].split(".")[-1]
    sd = (by_type(objs, ".SystemData") or [None])[0]
    new = []
    data_ids = []
    if hd_sub in ("HDLitSubTarget", "HDUnlitSubTarget"):
        if hd_sub == "HDLitSubTarget":
            existing = by_type(objs, "UniversalLitSubTarget")
            if existing:
                sub = existing[0]
                sub.update({"m_SGVersion": 2, "m_WorkflowMode": 1, "m_NormalDropOffSpace": 0, "m_ClearCoat": False, "m_BlendModePreserveSpecular": True})
            else:
                sub = {"m_SGVersion": 2, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget", "m_ObjectId": nid(),
                       "m_WorkflowMode": 1, "m_NormalDropOffSpace": 0, "m_ClearCoat": False, "m_BlendModePreserveSpecular": True}
                new.append(sub)
        else:
            sub = {"m_SGVersion": 2, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalUnlitSubTarget", "m_ObjectId": nid(),
                   "m_KeepLightingVariants": False, "m_DefaultDecalBlending": True, "m_DefaultSSAO": True}
            new.append(sub)
        target = urp_target(sub["m_ObjectId"], data_ids, surface=sd["m_SurfaceType"], alpha_mode=HD_BLEND_TO_URP.get(sd["m_BlendMode"], 0),
                            render_face=2 if sd["m_DoubleSidedMode"] == 0 else 0, alpha_clip=sd["m_AlphaTest"], ztest=sd["m_ZTest"], override=True)
    elif hd_sub == "DecalSubTarget":
        dd = by_type(objs, ".DecalData")[0]
        sub = {"m_SGVersion": 0, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalDecalSubTarget", "m_ObjectId": nid(),
               "m_DecalData": {"affectsAlbedo": dd["m_AffectsAlbedo"], "affectsNormalBlend": dd["m_AffectsNormal"], "affectsNormal": dd["m_AffectsNormal"],
                               "affectsMAOS": dd["m_AffectsMetal"] or dd["m_AffectsAO"] or dd["m_AffectsSmoothness"], "affectsEmission": dd["m_AffectsEmission"],
                               "drawOrder": dd["m_DrawOrder"], "supportLodCrossFade": False, "angleFade": False}}
        new.append(sub)
        target = urp_target(sub["m_ObjectId"], data_ids)
    elif hd_sub == "HDCanvasSubTarget":
        sub = {"m_SGVersion": 0, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalCanvasSubTarget", "m_ObjectId": nid()}
        hd_canvas = [ids[d["m_Id"]] for d in hd["m_Datas"] if d["m_Id"] in ids and ids[d["m_Id"]]["m_Type"].endswith(".CanvasData")]
        if hd_canvas:
            canvas = copy.deepcopy(hd_canvas[0])
            canvas["m_ObjectId"] = nid()
        else:
            canvas = {"m_SGVersion": 0, "m_Type": "UnityEditor.Rendering.Canvas.ShaderGraph.CanvasData", "m_ObjectId": nid(), "m_Version": 0, "m_AlphaClip": False, "m_DisableTint": False}
        new += [sub, canvas]
        data_ids.append(canvas["m_ObjectId"])
        target = urp_target(sub["m_ObjectId"], data_ids, surface=1)
    else:
        return "UNSUPPORTED " + hd_sub
    new.append(target)
    g["m_ActiveTargets"].append({"m_Id": target["m_ObjectId"]})
    objs.extend(new)
    save(path, objs, nl)
    return "added UniversalTarget/" + sub["m_Type"].split(".")[-1] + (" override" if target["m_AllowMaterialOverride"] else "") + f" surface={target['m_SurfaceType']} alpha={target['m_AlphaMode']} face={target['m_RenderFace']} clip={target['m_AlphaClip']}"

if __name__ == "__main__":
    for p in sys.argv[1:]:
        print(p, "->", add_urp_target(p))
