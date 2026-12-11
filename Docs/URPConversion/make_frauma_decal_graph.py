import sys, copy, uuid
sys.path.insert(0, ".")
import sg_tool as t
ROOT = "C:/Users/Derin/Documents/UnityProjects/Sinek2027/"
objs, nl = t.load(ROOT + "Library/PackageCache/com.unity.render-pipelines.universal@713cdbd875f7/Shaders/Decal.shadergraph")
ids = {o["m_ObjectId"]: o for o in objs}
g = t.graph(objs)
g["m_Path"] = "FRAUMA"

def find_node(name_pred):
    return [ids[n["m_Id"]] for n in g["m_Nodes"] if name_pred(ids[n["m_Id"]])]

base_prop = [o for o in objs if o.get("m_Name") == "Base Map" and o["m_Type"].endswith("Texture2DShaderProperty")][0]
normal_prop = [o for o in objs if o.get("m_Name") == "Normal Map" and o["m_Type"].endswith("Texture2DShaderProperty")][0]
blend_prop = [o for o in objs if o.get("m_Name") == "Normal Blend"][0]
base_prop["m_OverrideReferenceName"] = "_BaseColorMap"
normal_prop["m_OverrideReferenceName"] = "_NormalMap"

block = lambda n: find_node(lambda o: o.get("m_Name") == n)[0]
base_block, alpha_block = block("SurfaceDescription.BaseColor"), block("SurfaceDescription.Alpha")
base_prop_node = find_node(lambda o: o["m_Type"].endswith("PropertyNode") and o["m_Property"]["m_Id"] == base_prop["m_ObjectId"])[0]
sample_base = [ids[e["m_InputSlot"]["m_Node"]["m_Id"]] for e in g["m_Edges"] if e["m_OutputSlot"]["m_Node"]["m_Id"] == base_prop_node["m_ObjectId"]][0]
multiply_template = find_node(lambda o: o["m_Type"].endswith("MultiplyNode"))[0]

bulb, _ = t.load(ROOT + "Assets/Frauma.Sinek/Shaders/BulbShader.shadergraph")
bids = {o["m_ObjectId"]: o for o in bulb}
color_prop_t = [o for o in bulb if o["m_Type"].endswith("ColorShaderProperty")][0]
color_node_t = [o for o in bulb if o["m_Type"].endswith("PropertyNode") and o["m_Property"]["m_Id"] == color_prop_t["m_ObjectId"]][0]
cursor, _ = t.load(ROOT + "Assets/Frauma.Sinek/Shaders/GameplayCursor.shadergraph")
cids = {o["m_ObjectId"]: o for o in cursor}
split_t = [o for o in cursor if o["m_Type"].endswith("SplitNode")][0]

new = []
def clone_node(node, src_ids, x, y):
    n = copy.deepcopy(node); n["m_ObjectId"] = t.nid(); n["m_Group"] = {"m_Id": ""}
    n["m_DrawState"]["m_Position"].update({"x": x, "y": y})
    slots = []
    for s in node["m_Slots"]:
        sl = copy.deepcopy(src_ids[s["m_Id"]]); sl["m_ObjectId"] = t.nid(); new.append(sl); slots.append({"m_Id": sl["m_ObjectId"]})
    n["m_Slots"] = slots
    new.append(n); ids[n["m_ObjectId"]] = n; g["m_Nodes"].append({"m_Id": n["m_ObjectId"]})
    return n

color_prop = copy.deepcopy(color_prop_t)
color_prop.update({"m_ObjectId": t.nid(), "m_Guid": {"m_GuidSerialized": str(uuid.uuid4())}, "m_Name": "Base Color", "m_RefNameGeneratedByDisplayName": "Base Color",
                   "m_DefaultReferenceName": "_Base_Color", "m_OverrideReferenceName": "_BaseColor", "m_Value": {"r": 1.0, "g": 1.0, "b": 1.0, "a": 1.0}, "isMainColor": False})
opacity_prop = copy.deepcopy(blend_prop)
opacity_prop.update({"m_ObjectId": t.nid(), "m_Guid": {"m_GuidSerialized": str(uuid.uuid4())}, "m_Name": "Global Opacity", "m_RefNameGeneratedByDisplayName": "Global Opacity",
                     "m_DefaultReferenceName": "_Global_Opacity", "m_OverrideReferenceName": "_DecalBlend", "m_Value": 1.0, "m_FloatType": 1, "m_RangeValues": {"x": 0.0, "y": 1.0}})
new += [color_prop, opacity_prop]
g["m_Properties"] += [{"m_Id": color_prop["m_ObjectId"]}, {"m_Id": opacity_prop["m_ObjectId"]}]
for o in objs:
    if o["m_Type"].endswith("CategoryData"):
        o["m_ChildObjectList"] += [{"m_Id": color_prop["m_ObjectId"]}, {"m_Id": opacity_prop["m_ObjectId"]}]

color_node = clone_node(color_node_t, bids, -540.0, 120.0); color_node["m_Property"] = {"m_Id": color_prop["m_ObjectId"]}
for s in color_node["m_Slots"]:
    [o for o in new if o["m_ObjectId"] == s["m_Id"]][0]["m_DisplayName"] = "Base Color"
opacity_node = clone_node(ids[find_node(lambda o: o["m_Type"].endswith("PropertyNode") and o["m_Property"]["m_Id"] == blend_prop["m_ObjectId"])[0]["m_ObjectId"]], ids, -300.0, 420.0)
opacity_node["m_Property"] = {"m_Id": opacity_prop["m_ObjectId"]}
for s in opacity_node["m_Slots"]:
    [o for o in new if o["m_ObjectId"] == s["m_Id"]][0]["m_DisplayName"] = "Global Opacity"
tint = clone_node(multiply_template, ids, -240.0, 120.0)
split = clone_node(split_t, cids, -100.0, 260.0)
fade = clone_node(multiply_template, ids, 40.0, 320.0)

def edge(a, aslot, b, bslot):
    g["m_Edges"].append({"m_OutputSlot": {"m_Node": {"m_Id": a["m_ObjectId"]}, "m_SlotId": aslot}, "m_InputSlot": {"m_Node": {"m_Id": b["m_ObjectId"]}, "m_SlotId": bslot}})

g["m_Edges"] = [e for e in g["m_Edges"] if e["m_InputSlot"]["m_Node"]["m_Id"] not in (base_block["m_ObjectId"], alpha_block["m_ObjectId"])]
edge(sample_base, 0, tint, 0)
edge(color_node, 0, tint, 1)
edge(tint, 2, base_block, 0)
edge(tint, 2, split, 0)
edge(split, 4, fade, 0)
edge(opacity_node, 0, fade, 1)
edge(fade, 2, alpha_block, 0)

objs.extend(new)
t.save(ROOT + "Assets/Frauma.Sinek/Shaders/FraumaDecal.shadergraph", objs, "\n")
print("written", len(objs), "objects")
