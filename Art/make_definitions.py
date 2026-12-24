"""Writes the Merge Blocks' definition files into Content/MergeBlock, shaped like the stock powered blocks'.
Usage: make_definitions.py <Content folder>
Run again after changing a name, a recipe or the construction stages. The GUIDs are part of saved games: never change them."""
import json, math, os, sys

FOLDER, STEM, TITLE = "MergeBlock", "7d2e9b40-5c13-4fa8-8e67-3a91c4f0", "Merge Block"
OUT = os.path.join(sys.argv[1], FOLDER)
DESCRIPTION = ("Joins two ships into one. Bring the connection faces of two Merge Blocks of the same size together (1 m apart for large ones, "
               "0.25 m for small ones): they pull into line and the two grids become a single grid. Switch either block off to part them again. "
               "The side with the round lock is the connection face; nothing else can be built onto it. "
               "The lights are yellow while the block is ready to connect, green while it is connected and red while it is off. Needs no power.")
V23 = {"Game2": "2.3.0.1331", "System.Runtime": "1.0.0.0", "VRage": "2.3.0.1331"}
V40 = {"Game2": "4.0.0.2306", "System.Runtime": "1.0.0.0", "VRage": "4.0.0.2306"}
BLOCKS, MENU = "Game2:Keen.Game2.Simulation.WorldObjects.CubeBlocks.", "Game2:Keen.Game2.Simulation.StreamedUI.Categories."
PREFAB, COMPOSITE = "VRage:Keen.VRage.Core.Game.Definitions.PrefabDefinitionObjectBuilder", "VRage:Keen.VRage.DCS.Definitions.EntityCompositeDefinitionObjectBuilder"

# stock definitions
HOLLOW, EFFICIENCY = "3dca2cf9-e9b5-4df4-99ed-f7d12f2fce7b", "30e09afc-4437-49fe-aff5-54553d05d3c4"
EFFECTS_OF_CONTROL_PANEL, PARKING = "ea688c5e-3d20-4a08-a688-0d726a3554e4", "60ccbebe-d1e2-4ff5-8c01-13b9c711a998"
DUMMY_TERMINAL, DUMMY_PARTICLES = "b15d441f-88d0-4722-a377-7adfd75579e7", "e9f28118-a0cf-4c6c-b6ad-2e0719e6cf5a"
SCAFFOLD, RAW = "4050183d-1340-4643-b8b9-124981f2121d", "03a61f23-40d5-48bf-9fed-f9df6540fdf3"
ITEMS = {  # name: (item, kg each)
    "electronic parts": ("3df97616-e714-4ddc-baa6-d8fa2df800ce", 5), "motor": ("13fe6b89-4d27-4291-88c0-d0ba06065fa0", 25),
    "steel tube": ("b4216d5c-5c05-4788-a737-e6cd42c9f635", 5), "construction component": ("824e331b-a798-479e-9276-5d35dc02df35", 5),
    "steel plate": ("292eba9e-e5f8-4951-8038-e476a677b584", 35),
    "heavy-duty plate": ("471510bf-8796-4252-b2c4-536782f91fd6", 120)}
needs = {HOLLOW, EFFICIENCY, EFFECTS_OF_CONTROL_PANEL, PARKING, DUMMY_TERMINAL, DUMMY_PARTICLES, SCAFFOLD, RAW} | {i for i, _ in ITEMS.values()}

# component keys of the stock "powerable block" templates
OWNER, CHILD, RENDER, MODEL, BREAKABLE, POWERABLE, EFFECTS, AUDIO, DECALS = (
    "b7bf405c-71aa-46a1-a5ec-4c690f2ab7e3", "e58b8f69-45da-40d4-82b0-f1a82564a53a", "a1687822-b4c2-4bcb-961e-3e44fae3221d",
    "d358358e-30b3-484a-b8b8-2e5568c7298b", "bc5652a0-1296-4040-adc3-a2b9c35d5afc", "4f2bc5f9-6a6d-4347-a1eb-5937cbce6727",
    "72e2ef60-d699-48a2-9959-4e246eecdacc", "24f8dfe2-6b3f-4764-a9db-6e4383dcae5d", "30a7eb7b-1873-479a-b7d8-fe5db6a0567e")
SERVER_KEYS = [OWNER, CHILD, MODEL, POWERABLE]
CLIENT_KEYS = [OWNER, CHILD, RENDER, MODEL, POWERABLE, EFFECTS, AUDIO, DECALS]
BREAKABLE_TAGS = ["IBlockPhysicsColliderProvider", "PhysicsColliderProvider", "IMountPointModifier", "IIntegrityModifier", "BreakableBlockComponent"]

manifest = []
delta = lambda keys, changed, removed: {"$DeltaEncoded": True, "Keys": keys, "Changed": changed, "Removed": removed}
update = lambda i, v: {"Kind": "Update", "Index": i, "Value": v}
insert = lambda i, v: {"Kind": "Insert", "Index": i, "Value": v}
xyz = lambda x, y, z: {"X": x, "Y": y, "Z": z}


def write(guid, file, type_, value, origin, bundles=V23):
    bundles = {k: v for k, v in bundles.items() if k != "Game2" or type_.startswith("Game2") or type_ in (PREFAB, COMPOSITE)}
    with open(os.path.join(OUT, file), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"$Bundles": bundles, "$Type": type_, "$Value": {"Guid": guid, **value}}, f, indent=2)
    manifest.append((guid, file, origin))


def merge_block(series, name, metres, pcu, recipe):
    ours = lambda n: "%s%x%03x" % (STEM, series, n)
    key = lambda n: "%s%x%03x" % (STEM, series + 8, n)   # list entry keys
    binding, server, client, server_comp, client_comp, block, model, recipe_def = (ours(i) for i in range(1, 9))
    whole, fractured, bent, icon = (ours(i) for i in range(0x10, 0x14))
    ref = lambda g: "{G}" + g

    write(binding, f"{name}.def", "VRage:Keen.VRage.Multiplayer.Data.PrefabBindingDefinitionObjectBuilder", {"ServerComposite": server_comp, "ClientPrefab": client}, "e90997d9-6c5d-4493-ba8b-8bda08151bed")
    # The model has no separate fracture pieces, so the "breakable" part goes, as in the stock 25 cm Sensor.
    write(server, f"{name}_Server.def", PREFAB, {"_entity": {"Definition": server_comp, "ObjectBuilders": delta(SERVER_KEYS, [], [BREAKABLE])}}, "1fa87190-7256-4125-9fda-29ce92b98f86")
    write(client, f"{name}_Client.def", PREFAB, {"_entity": {"Definition": client_comp, "ObjectBuilders": delta(CLIENT_KEYS, [], [BREAKABLE])}}, "57ffe0a6-678c-4090-afc8-b344b970f474")
    tags = {"$DeltaEncoded": True, "RemovedKeys": BREAKABLE_TAGS, "ModifiedKeys": [{"$Key": "IBoundsProvider", "$Value": POWERABLE}]}
    write(server_comp, f"{name}_ServerComposition.def", COMPOSITE, {"TagSlots": tags,
        "Components": delta(SERVER_KEYS, [update(2, {"Definition": model}), update(3, {"Definition": block})], [BREAKABLE])}, "d6b1a072-ef93-47fe-836d-165b00dac2dc")
    write(client_comp, f"{name}_ClientComposition.def", COMPOSITE, {"TagSlots": tags,
        "Components": delta(CLIENT_KEYS, [update(3, {"Definition": model}), update(4, {"Definition": block}), update(5, {"Definition": EFFECTS_OF_CONTROL_PANEL})], [BREAKABLE])},
        "5931874e-15e7-4b21-aee9-68a125b76778")

    # The game multiplies a recipe by block mass / recipe mass, rounded but at least 1. The amounts are only right if
    # that comes to 1, so check it with the game's own formula for the mass.
    cells = (metres / 0.25) ** 3
    weight = sum(ITEMS[i][1] * n for i, n in recipe)
    curve = 7
    mass = curve * math.sqrt(cells) * math.log10(cells) + 5
    assert max(1, round(mass / weight)) == 1, (name, mass, weight)
    print(f"{name}: {mass:.0f} kg block, {weight} kg of parts")
    write(block, f"{name}_PowerableBlockDefinition.def", BLOCKS + "PowerableBlockDefinitionObjectBuilder", {
        "UIData": {"Name": TITLE, "Icon": ref(icon)},
        "MountPointGeneratorSettings": {"Directions": "Forward, Backward, Left, Right, Down"},   # everywhere but the connection face, which is the top
        "Density": HOLLOW, "Recipe": recipe_def, "RecipeEfficiency": EFFICIENCY,
        "BlockKind": KIND, "PCU": pcu, "ConsumedResource": None}, "794c5233-6a1c-4932-b37c-03a0e539d069")

    part = lambda n, mesh, show, material=None: {"Key": key(n), "Value": {"MeshPart": mesh, "ShowPart": show, "SetMaterial": material, "ResetToSkinMaterial": False, "ApplyOnlyWhenDamaged": False}}
    stage = lambda n, ratio, at, parts: {"Key": key(n), "Value": {"BuildRatioLowerBound": ratio, "Model": at, "PartChanges": {"_data": parts}}}
    dummy = lambda what, type_, scale, section: {"Name": what, "Transform": {"Transform": {"Position": xyz(0.125, 0.125, 0.125), "Orientation": {"X": 0, "Y": 0, "Z": 0, "W": 1}}, "EulerHint": xyz(0, 0, 0)},
        "Scale": xyz(scale, scale, scale), "Type": type_, "SupportingFracture": None, "HighlightSection": {"Id": section} if section else None}
    metals = ["PaintedMetalColorable", "PaintedMetalDarker", "BrushedMetal"]
    parts = metals + ["PaintedMetalYellow", "EmissiveGreen"]
    write(model, f"{name}_BlockModelDefinition.def", BLOCKS + "Models.BlockModelComponentDefinitionObjectBuilder", {
        "Model": ref(whole),
        "Dummies": delta([key(1), key(2)], [insert(0, dummy("Terminal", DUMMY_TERMINAL, metres + 0.01, "TerminalFront")), insert(1, dummy("ParticleEffects", DUMMY_PARTICLES, metres * 0.4, None))], []),
        "FractureModel": ref(fractured), "DamagedModel": ref(bent),
        "BuildProgressModels": [
            stage(0x10, 0, ref(fractured), [part(0x20 + i, p, False) for i, p in enumerate(parts)] + [part(0x28, "Scaffold-BrushedMetal", None, SCAFFOLD)]),
            stage(0x11, 0.3, None, [part(0x30, "Scaffold-BrushedMetal", False)] + [part(0x31 + i, p, True, RAW) for i, p in enumerate(metals)]),
            stage(0x12, 1, ref(whole), [])]}, "f104e970-bdcc-4a09-892d-8cc96e039998", V40)
    # All of it is needed before the block works.
    write(recipe_def, f"{name}_CubeBlockRecipeDefinition.def", BLOCKS + "CubeBlockRecipeDefinitionObjectBuilder", {
        "CriticalItems": [{"Key": key(0x40 + i), "Value": {"Item": ITEMS[what][0], "Amount": n}} for i, (what, n) in enumerate(recipe)]}, "eef8dd23-6600-4fc8-bebb-3c50d3d34e37")
    for g, file in ((whole, f"Models/{name}.vrm"), (fractured, f"Models/{name}_Fractured.vrm"), (bent, f"Models/{name}_Deformed.vrm"), (icon, f"Icons/{name}_Icon.png")):
        manifest.append((g, file, "file"))


os.makedirs(OUT, exist_ok=True)
KIND, GROUP = STEM + "0001", STEM + "0002"
# motors for the magnets' coils, electronics to steer them, plates to carry a whole ship on one face
merge_block(1, "MergeBlock50", 0.5, 25, [("electronic parts", 1), ("motor", 1), ("steel tube", 1), ("construction component", 2)])
merge_block(2, "MergeBlock250", 2.5, 100, [("electronic parts", 2), ("motor", 4), ("steel tube", 12), ("construction component", 10), ("steel plate", 6), ("heavy-duty plate", 2)])
write(KIND, "MergeBlock_BlockKindDefinition.def", MENU + "BlockKindDefinitionObjectBuilder", {
    "Name": TITLE, "Description": DESCRIPTION, "OrderingPriority": 0, "BlockGroups": [{"Key": STEM + "8001", "Value": GROUP}]}, "kind")
write(GROUP, "MergeBlock_BlockGroupDefinition.def", MENU + "BlockGroupDefinitionObjectBuilder", {
    "Name": TITLE, "Order": 50, "Subcategories": [{"Key": STEM + "8002", "Value": PARKING}], "BlockKinds": []}, "group")
# The yellow light: the stock green light with the colour of the stock yellow paint, as bright as the green one.
write(STEM + "0010", "MergeBlock_LightYellow.def", "VRage:Keen.VRage.Core.Render.Materials.Templates.PBRMaterialDefinitionObjectBuilder", {
    "DefaultState": "28b46a4e-18ee-459f-a3b1-f268e7a20801", "PinTextures": False, "ColorMetalTexture": "{G}e9f84ac6-9f89-4b71-bf8e-f692851c1fa7",
    "NormalRoughnessTexture": "{G}897d2860-3dec-4627-95c8-1c12c99a81cc", "ExtensionsTexture": "{G}a19ce6a6-6750-40ab-8131-97fb55710dde",
    "EmissivityMultiplier": 12}, "material", {"System.Runtime": "1.0.0.0", "VRage": "2.0.1.2878"})
with open(os.path.join(OUT, "manifest.txt"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# GUID | file | the stock definition it is a copy of (or kind, group, file). Written by Art/make_definitions.py.\n")
    f.writelines(" | ".join(m) + "\n" for m in manifest)
    f.writelines(f"{g} | - | needs\n" for g in sorted(needs))
print(len(manifest), "entries")
