"""Maakt levels met gebakken licht: /Game/Maps/Dagbesteding_Licht, Testarena en Ziekenhuis.

Nodig: map Import (of FF_IMPORT) met <id>.glb, <id>.json en Texturen, gemaakt door Scripts/naar_unreal.py.
Draaien via Scripts/Gebakken-maps-importeren.bat. Het oude level /Game/Maps/Dagbesteding blijft zoals het is.
Bestaat een nieuw level al, dan gaat er eerst een kopie van Content/Maps naar Saved/MapBackups.
"""
import json
import os
import shutil
import time

import unreal

LEVELS = {"dagbesteding": "/Game/Maps/Dagbesteding_Licht", "arena": "/Game/Maps/Testarena", "ziekenhuis": "/Game/Maps/Ziekenhuis"}
BASIS = "/Game/Gebakken"
SRC = os.environ.get("FF_IMPORT") or os.path.join(
    unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_dir()), "Import")
# Afstand (cm) waarop meubels en klein spul verdwijnen
AFSTAND = {0: 0, 1: 16000, 2: 5000}   # op Laag telt 60% hiervan; auto's en zandzakken zijn dekking
HELDERHEID = 1.6   # hoe fel het gebakken licht is; daarna per map te regelen in M_*-materialen

assets = unreal.EditorAssetLibrary
tools = unreal.AssetToolsHelpers.get_asset_tools()
lib = unreal.MaterialEditingLibrary
levels = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
meshes = unreal.get_editor_subsystem(unreal.StaticMeshEditorSubsystem)


def importeer(bestand, map_):
    t = unreal.AssetImportTask()
    t.filename, t.destination_path = bestand, map_
    t.automated = t.replace_existing = t.save = True
    tools.import_asset_tasks([t])
    return list(t.imported_object_paths)


vers = set()    # texturen die deze keer al ingelezen zijn


def textuur(naam, bestand):
    """Leest een textuur in; een bestaande wordt een keer per run vervangen, zodat een nieuwe lichtkaart ook echt aankomt."""
    pad = BASIS + "/Texturen/" + naam
    if naam not in vers:
        vers.add(naam)
        importeer(os.path.join(SRC, "Texturen", bestand), BASIS + "/Texturen")
    t = assets.load_asset(pad)
    if not t:
        raise RuntimeError("Textuur ontbreekt: " + naam)
    c = unreal.TextureCompressionSettings
    if naam.endswith("_licht") or "_spiegel_" in naam:
        t.set_editor_property("srgb", False)
        t.set_editor_property("compression_settings", c.TC_VECTOR_DISPLACEMENTMAP)   # RGBA8, zonder blokjes
        if naam.endswith("_licht"):
            t.set_editor_property("mip_gen_settings", unreal.TextureMipGenSettings.TMGS_NO_MIPMAPS)
    elif naam.endswith("_n"):
        t.set_editor_property("srgb", False)
        t.set_editor_property("compression_settings", c.TC_NORMALMAP)
        t.set_editor_property("flip_green_channel", True)    # bestanden zijn OpenGL-stijl
    elif naam.endswith("_m"):
        t.set_editor_property("srgb", False)
        t.set_editor_property("compression_settings", c.TC_MASKS)
    assets.save_loaded_asset(t)
    return t


CODE = """
float3 licht = Licht * Licht * 8.0;
licht = pow(max(licht, 0.0001), 0.65);
licht *= 1.5 / (1.0 + 0.45 * dot(licht, float3(0.333, 0.333, 0.333)));
float3 basis = Kleur.rgb * Tint.rgb;
float3 ng = normalize(Parameters.TangentToWorld[2]);
float3 n = ng;
#if NORMAAL
n = normalize(mul(float3(Reliëf.xy * NormaalSterkte, Reliëf.z), Parameters.TangentToWorld));
float3 l = float3(0.37, 0.42, 0.83);
licht *= clamp((dot(n, l) + 1.3) / (dot(ng, l) + 1.3), 0.4, 1.7);
#endif
float3 uit = (basis * (1.0 - Metaal) + 0.035) * licht + Gloed.rgb;
Dekking = 1.0;
#if SPIEGEL
float g = saturate((1.0 - Ruw) * Glad);
float3 v = Parameters.CameraVector;
if (dot(n, v) < 0.0) n = -n;    // achterkant van een ruit of blad: anders telt die als volle spiegel
float3 r = reflect(-v, n);
float2 puv = float2(atan2(r.x, -r.y) / 6.2831853 + 0.5, acos(clamp(r.z, -1.0, 1.0)) / 3.14159265);
float3 s = Texture2DSampleLevel(Spiegel, SpiegelSampler, puv, (1.0 - g) * 6.0).rgb;
s = s * s * 8.0;
float f = 0.04 + 0.96 * pow(1.0 - saturate(dot(n, v)), 5.0);
uit += s * clamp(dot(licht, float3(0.6, 0.6, 0.6)), 0.15, 1.0) * lerp(float3(f, f, f) * g, basis, Metaal);
#if GLAS
Dekking = saturate(0.125 + f);
uit = lerp(Tint.rgb * 0.3, s, clamp(f * 2.0, 0.2, 1.0));
#endif
#endif
return uit * Helderheid;
""".replace("Reliëf", "Relief")


def hoofdmateriaal(opties, wit, vlak, pano):
    """Een ongelicht materiaal: textuur x gebakken licht, met naar keuze relief, spiegeling, uitgeknipt en glas."""
    naam = "M_Gebakken_" + "_".join(sorted(opties)) if opties else "M_Gebakken"
    pad = BASIS + "/Materialen/" + naam
    if assets.does_asset_exist(pad):
        return assets.load_asset(pad)
    m = tools.create_asset(naam, BASIS + "/Materialen", unreal.Material, unreal.MaterialFactoryNew())
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    if "GLAS" in opties:
        m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    elif "KNIP" in opties:
        m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_MASKED)
        m.set_editor_property("opacity_mask_clip_value", 0.4)
    m.set_editor_property("two_sided", "GLAS" in opties or "KNIP" in opties)
    y = [0]

    def knoop(klasse, **eig):
        e = lib.create_material_expression(m, klasse, -900, y[0])
        y[0] += 180
        for k, w in eig.items():
            e.set_editor_property(k, w)
        return e

    def plaatje(param, tex, soort, uv=None):
        e = knoop(unreal.MaterialExpressionTextureSampleParameter2D, parameter_name=param, texture=tex, sampler_type=soort)
        if uv is not None:
            c = knoop(unreal.MaterialExpressionTextureCoordinate, coordinate_index=uv)
            lib.connect_material_expressions(c, "", e, "UVs")
        return e

    T = unreal.MaterialSamplerType
    kleur = plaatje("Kleur", wit, T.SAMPLERTYPE_COLOR)
    inv = [("Kleur", kleur, "RGB")]
    if "KAART" in opties:
        inv.append(("Licht", plaatje("Lichtkaart", pano, T.SAMPLERTYPE_LINEAR_COLOR, 1), "RGB"))
    else:
        rg = knoop(unreal.MaterialExpressionTextureCoordinate, coordinate_index=1)
        b = knoop(unreal.MaterialExpressionComponentMask, r=True, g=False, b=False, a=False)
        lib.connect_material_expressions(knoop(unreal.MaterialExpressionTextureCoordinate, coordinate_index=2), "", b, "")
        samen = knoop(unreal.MaterialExpressionAppendVector)
        lib.connect_material_expressions(rg, "", samen, "A")
        lib.connect_material_expressions(b, "", samen, "B")
        inv.append(("Licht", samen, ""))
    inv.append(("Tint", knoop(unreal.MaterialExpressionVectorParameter, parameter_name="Tint", default_value=unreal.LinearColor(1, 1, 1, 1)), ""))
    inv.append(("Gloed", knoop(unreal.MaterialExpressionVectorParameter, parameter_name="Gloed", default_value=unreal.LinearColor(0, 0, 0, 0)), ""))
    for p, w in (("Ruw", 0.8), ("Metaal", 0.0), ("Helderheid", HELDERHEID)):
        inv.append((p, knoop(unreal.MaterialExpressionScalarParameter, parameter_name=p, default_value=w), ""))
    if "RELIEF" in opties:
        inv.append(("Relief", plaatje("Normaal", vlak, T.SAMPLERTYPE_NORMAL), "RGB"))
        inv.append(("NormaalSterkte", knoop(unreal.MaterialExpressionScalarParameter, parameter_name="NormaalSterkte", default_value=1.0), ""))
    if "SPIEGEL" in opties:
        inv.append(("Spiegel", knoop(unreal.MaterialExpressionTextureObjectParameter, parameter_name="Spiegel", texture=pano, sampler_type=T.SAMPLERTYPE_LINEAR_COLOR), ""))
        if "GLAD" in opties:
            inv.append(("Glad", plaatje("Glad", textuur("paint_m", "paint_m.png"), T.SAMPLERTYPE_MASKS), "R"))
        else:
            inv.append(("Glad", knoop(unreal.MaterialExpressionConstant, r=1.0), ""))

    c = lib.create_material_expression(m, unreal.MaterialExpressionCustom, -300, 0)
    c.set_editor_property("output_type", unreal.CustomMaterialOutputType.CMOT_FLOAT3)
    defs = "".join("#define %s %d\n" % (d, o in opties) for d, o in (("NORMAAL", "RELIEF"), ("SPIEGEL", "SPIEGEL"), ("GLAS", "GLAS")))
    c.set_editor_property("code", defs + CODE + "#undef NORMAAL\n#undef SPIEGEL\n#undef GLAS\n")
    ingangen = []
    for n, _, _ in inv:
        i = unreal.CustomInput()
        i.set_editor_property("input_name", n)
        ingangen.append(i)
    c.set_editor_property("inputs", ingangen)
    uit = unreal.CustomOutput()
    uit.set_editor_property("output_name", "Dekking")
    uit.set_editor_property("output_type", unreal.CustomMaterialOutputType.CMOT_FLOAT1)
    c.set_editor_property("additional_outputs", [uit])
    for n, e, kanaal in inv:
        if not lib.connect_material_expressions(e, kanaal, c, n):
            raise RuntimeError("Materiaal %s: %s niet verbonden" % (naam, n))
    lib.connect_material_property(c, "return", unreal.MaterialProperty.MP_EMISSIVE_COLOR) or \
        lib.connect_material_property(c, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    if "GLAS" in opties:
        lib.connect_material_property(c, "Dekking", unreal.MaterialProperty.MP_OPACITY)
    elif "KNIP" in opties:
        lib.connect_material_property(kleur, "A", unreal.MaterialProperty.MP_OPACITY_MASK)
    lib.recompile_material(m)
    assets.save_loaded_asset(m)
    return m


def lineair(c):
    f = lambda x: x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4
    return [f(max(0.0, x)) for x in c[:3]]


def materialen(info):
    tex = {n: textuur(n, b) for n, b in info["texturen"].items()}
    mid, uit = info["id"], {}
    pano0 = tex[mid + "_spiegel_buiten"]
    wit = assets.load_asset("/Engine/EngineResources/WhiteSquareTexture")
    vlak = unreal.load_object(None, "/Engine/EngineMaterials/DefaultNormal.DefaultNormal")   # staat niet in het assetregister
    if not wit or not vlak:
        raise RuntimeError("Standaardtextuur van Unreal niet gevonden")
    for naam, d in info["materialen"].items():
        heeft_n = d["tex"] and d["nrm"] > 0 and not d["cut"] and d["tex"] + "_n" in tex
        glad = bool(d["spiegel"] and d["tex"] and d["tex"] + "_m" in tex)
        o = {k for k, w in (("KAART", d["kaart"]), ("RELIEF", heeft_n), ("SPIEGEL", d["spiegel"]), ("GLAD", glad),
                            ("KNIP", d["cut"]), ("GLAS", d["glass"])) if w}
        pad = "%s/Materialen/%s/MI_%s" % (BASIS, mid, naam)
        mi = assets.load_asset(pad) if assets.does_asset_exist(pad) else tools.create_asset(
            "MI_" + naam, "%s/Materialen/%s" % (BASIS, mid), unreal.MaterialInstanceConstant, unreal.MaterialInstanceConstantFactoryNew())
        lib.set_material_instance_parent(mi, hoofdmateriaal(o, wit, vlak, pano0))
        lib.set_material_instance_vector_parameter_value(mi, "Tint", unreal.LinearColor(*lineair(d["col"]), 1))
        if d["em"]:
            lib.set_material_instance_vector_parameter_value(mi, "Gloed", unreal.LinearColor(*[c * d["em"][1] for c in lineair(d["em"][0])], 1))
        ruw = min(1.0, max(0.0, 0.5 * d["rough"] - 0.25)) if glad else d["rough"]
        lib.set_material_instance_scalar_parameter_value(mi, "Ruw", ruw)
        lib.set_material_instance_scalar_parameter_value(mi, "Metaal", d["metal"])
        if d["tex"]:
            lib.set_material_instance_texture_parameter_value(mi, "Kleur", tex[d["tex"]])
        if heeft_n:
            lib.set_material_instance_texture_parameter_value(mi, "Normaal", tex[d["tex"] + "_n"])
            lib.set_material_instance_scalar_parameter_value(mi, "NormaalSterkte", d["nrm"])
        if d["kaart"]:
            lib.set_material_instance_texture_parameter_value(mi, "Lichtkaart", tex[mid + "_licht"])
        if d["spiegel"]:
            lib.set_material_instance_texture_parameter_value(mi, "Spiegel", tex["%s_spiegel_%s" % (mid, d["spiegel"])])
        if glad:
            lib.set_material_instance_texture_parameter_value(mi, "Glad", tex[d["tex"] + "_m"])
        lib.update_material_instance(mi)
        assets.save_loaded_asset(mi, False)
        uit[naam] = mi
    return uit


def zet(cls, loc, rot, label, folder):
    a = actors.spawn_actor_from_class(cls, loc, rot)
    if not a:
        raise RuntimeError("Kon %s niet plaatsen" % label)
    a.set_actor_label(label)
    a.set_folder_path(folder)
    return a


def level(info, mats):
    mid, pad = info["id"], LEVELS[info["id"]]
    map_ = "%s/Vormen/%s" % (BASIS, mid)
    if assets.does_directory_exist(map_):
        assets.delete_directory(map_)
    importeer(os.path.join(SRC, mid + ".glb"), map_)
    vormen = {}
    for p in assets.list_assets(map_, recursive=True):
        o = assets.load_asset(p)
        if isinstance(o, unreal.StaticMesh):
            vormen[o.get_name()] = o
    mist = [m["naam"] for m in info["meshes"] if m["naam"] not in vormen]
    if mist:
        raise RuntimeError("%d vormen niet geimporteerd, bijv. %s; wel: %s" % (len(mist), mist[:3], list(vormen)[:3]))

    if assets.does_asset_exist(pad):
        root = unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_content_dir())
        dst = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_saved_dir()), "MapBackups", time.strftime("%Y-%m-%d_%H%M%S"))
        shutil.copytree(os.path.join(root, "Maps"), dst)
        levels.load_level(pad)
        actors.destroy_actors(actors.get_all_level_actors())
    elif not levels.new_level(pad):
        raise RuntimeError("Kon geen nieuw level maken: " + pad)

    for m in info["meshes"]:
        v = vormen[m["naam"]]
        b = meshes.get_lod_build_settings(v, 0)
        b.set_editor_property("use_full_precision_u_vs", True)    # anders verspringt de lichtkaart
        b.set_editor_property("generate_lightmap_u_vs", False)
        b.set_editor_property("recompute_normals", False)
        meshes.set_lod_build_settings(v, 0, b)
        v.set_material(0, mats[m["materiaal"]])
        assets.save_loaded_asset(v, False)
        a = zet(unreal.StaticMeshActor, unreal.Vector(), unreal.Rotator(), m["naam"], "Beeld")
        c = a.static_mesh_component
        c.set_static_mesh(v)
        c.set_collision_profile_name("NoCollision")
        c.set_editor_property("cast_shadow", m["tier"] == 0 and info["materialen"][m["materiaal"]]["kaart"])
        if AFSTAND[m["tier"]]:
            c.set_editor_property("ld_max_draw_distance", AFSTAND[m["tier"]])

    kubus = assets.load_asset("/Engine/BasicShapes/Cube")
    for i, b in enumerate(info["botsing"]):
        rot = unreal.MathLibrary.make_rotation_from_axes(unreal.Vector(*b["x"]), unreal.Vector(*b["y"]), unreal.Vector(*b["z"]))
        a = zet(unreal.StaticMeshActor, unreal.Vector(*b["plek"]), rot, "Botsing_%03d" % i, "Botsing")
        a.set_actor_scale3d(unreal.Vector(*[s / 100.0 for s in b["maat"]]))
        c = a.static_mesh_component
        c.set_static_mesh(kubus)
        c.set_collision_profile_name("BlockAll")
        c.set_editor_property("cast_shadow", False)
        a.set_actor_hidden_in_game(True)

    # Licht is alleen nog voor spelers en wapens: de map zelf is al belicht.
    zon = zet(unreal.DirectionalLight, unreal.Vector(0, 0, 1500), unreal.MathLibrary.make_rot_from_x(unreal.Vector(-0.3838, -0.5481, -0.7431)), "Zon", "Licht")
    c = zon.get_component_by_class(unreal.DirectionalLightComponent)
    c.set_mobility(unreal.ComponentMobility.MOVABLE)
    c.set_editor_property("intensity", 3.0)
    c.set_editor_property("light_color", unreal.Color(r=255, g=235, b=204))
    lucht = zet(unreal.SkyLight, unreal.Vector(0, 0, 300), unreal.Rotator(), "Omgevingslicht", "Licht")
    c = lucht.get_component_by_class(unreal.SkyLightComponent)
    c.set_mobility(unreal.ComponentMobility.MOVABLE)
    # Vaste grijze kubus: zelf de lucht opnemen mislukt in het verpakte spel, dan zijn spelers zwart
    c.set_editor_property("source_type", unreal.SkyLightSourceType.SLS_SPECIFIED_CUBEMAP)
    c.set_editor_property("cubemap", unreal.load_object(None, "/Engine/EngineResources/GrayLightTextureCube.GrayLightTextureCube"))
    c.set_editor_property("intensity", 1.2)
    c.set_editor_property("lower_hemisphere_is_black", False)
    koepel(info, mats)
    if mid in ("dagbesteding", "arena"):    # andere maps hebben zelf gras tot de horizon (en een kelder waar dit vlak doorheen zou lopen)
        grasland(textuur("grass", "grass.jpg"))
    pp = zet(unreal.PostProcessVolume, unreal.Vector(), unreal.Rotator(), "Belichting", "Licht")
    pp.set_editor_property("unbound", True)
    s = pp.get_editor_property("settings")
    for k, w in (("auto_exposure_method", unreal.AutoExposureMethod.AEM_MANUAL), ("auto_exposure_apply_physical_camera_exposure", False),
                 ("auto_exposure_bias", 0.0), ("bloom_intensity", 0.3), ("vignette_intensity", 0.25)):
        s.set_editor_property("override_" + k, True)
        s.set_editor_property(k, w)
    pp.set_editor_property("settings", s)

    n, eigen = 0, info.get("map") if mid not in ("dagbesteding", "arena") else None

    def punt(p, yaw=0.0, op=0.0):    # Unity (meters, z naar voren) -> Unreal (centimeters)
        return unreal.Vector(p[0] * 100, -p[2] * 100, p[1] * 100 + op), unreal.Rotator(0, 0, yaw - 90)

    for team in (1, 2):
        if mid == "dagbesteding":
            plekken = [(t.translation, t.rotation.rotator()) for t in unreal.FFMapBuilder.get_spawns(team)]
        elif eigen:
            plekken = [punt(p, yaw, 95) for p, yaw in eigen["spawns"][team - 1]]
        else:
            zijde = -1 if team == 1 else 1
            plekken = [(unreal.Vector(-500 + (i % 4) * 330, zijde * (2500 + (i // 4) * 150), 100), unreal.Rotator(0, 0, -90 * zijde)) for i in range(12)]
        for i, (plek, rot) in enumerate(plekken):
            a = zet(unreal.PlayerStart, plek, rot, "Team%d_%02d" % (team, i + 1), "Spawns/Team %d" % team)
            a.set_editor_property("player_start_tag", "Team%d" % team)
            n += 1
    t = unreal.FFMapBuilder.get_spectator_start()
    plek, rot = (t.translation, t.rotation.rotator()) if mid == "dagbesteding" else (unreal.Vector(0, 2900, 1200), unreal.Rotator(0, -20, -90))
    if eigen:
        plek, rot = punt(eigen["toeschouwer"])
        doelen = [("Vermist_%02d" % (i + 1), p, yaw, ["Survivor", houding]) for i, (p, yaw, houding) in enumerate(eigen["vermisten"])]
        doelen += [("Ophaalpunt_%d" % (i + 1), p, 0, ["Rescue", str(straal), "Team%d" % (i + 1)]) for i, (p, straal) in enumerate(eigen["ophalen"])]
        doelen += [("Zone_" + naam, p, 0, ["Zone", naam]) for p, naam in eigen["zones"]]
        for naam, p, yaw, tags in doelen:
            zet(unreal.TargetPoint, *punt(p, yaw), naam, "Speelpunten").set_editor_property("tags", [unreal.Name(t) for t in tags])
    zet(unreal.PlayerStart, plek, rot, "Toeschouwer", "Spawns").set_editor_property("player_start_tag", "Spectator")
    if not levels.save_current_level():
        raise RuntimeError("Level opslaan mislukt: " + pad)
    unreal.log("[gebakken] KLAAR %s: %d vormen, %d materialen, %d botsvormen, %d spawns" % (pad, len(info["meshes"]), len(mats), len(info["botsing"]), n))


def koepel(info, mats):
    """Fotolucht op een grote bol om de map."""
    foto = info.get("lucht", "lucht2d")
    pad = BASIS + "/Materialen/M_Lucht" + foto[7:]
    if not assets.does_asset_exist(pad):
        m = tools.create_asset("M_Lucht" + foto[7:], BASIS + "/Materialen", unreal.Material, unreal.MaterialFactoryNew())
        m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
        m.set_editor_property("two_sided", True)
        m.set_editor_property("is_sky", True)
        t = lib.create_material_expression(m, unreal.MaterialExpressionTextureObjectParameter, -700, 0)
        t.set_editor_property("parameter_name", "Lucht")
        t.set_editor_property("texture", textuur_lucht(foto))
        t.set_editor_property("sampler_type", unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR)
        h = lib.create_material_expression(m, unreal.MaterialExpressionScalarParameter, -700, 250)
        h.set_editor_property("parameter_name", "Helderheid")
        h.set_editor_property("default_value", HELDERHEID * 1.3)
        c = lib.create_material_expression(m, unreal.MaterialExpressionCustom, -350, 0)
        c.set_editor_property("output_type", unreal.CustomMaterialOutputType.CMOT_FLOAT3)
        c.set_editor_property("code", "float3 r = -Parameters.CameraVector;\nfloat2 uv = float2(atan2(r.x, -r.y) / 6.2831853 + 0.5, acos(clamp(r.z, -1.0, 1.0)) / 3.14159265);\nreturn min(Texture2DSampleLevel(Lucht, LuchtSampler, uv, 0).rgb, 20.0) * Helderheid;")
        ing = []
        for n in ("Lucht", "Helderheid"):
            i = unreal.CustomInput()
            i.set_editor_property("input_name", n)
            ing.append(i)
        c.set_editor_property("inputs", ing)
        lib.connect_material_expressions(t, "", c, "Lucht")
        lib.connect_material_expressions(h, "", c, "Helderheid")
        lib.connect_material_property(c, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
        lib.recompile_material(m)
        assets.save_loaded_asset(m)
    a = zet(unreal.StaticMeshActor, unreal.Vector(), unreal.Rotator(), "Lucht", "Licht")
    a.set_actor_scale3d(unreal.Vector(1600, 1600, 1600))
    c = a.static_mesh_component
    c.set_static_mesh(assets.load_asset("/Engine/BasicShapes/Sphere"))
    c.set_material(0, assets.load_asset(pad))
    c.set_collision_profile_name("NoCollision")
    c.set_editor_property("cast_shadow", False)


def grasland(gras):
    """Grasveld buiten de map tot aan de horizon, anders zie je achter het hek een grijze rand."""
    pad = BASIS + "/Materialen/M_Grasland"
    if not assets.does_asset_exist(pad):
        m = tools.create_asset("M_Grasland", BASIS + "/Materialen", unreal.Material, unreal.MaterialFactoryNew())
        m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
        plek = lib.create_material_expression(m, unreal.MaterialExpressionWorldPosition, -900, 0)
        t = lib.create_material_expression(m, unreal.MaterialExpressionTextureObjectParameter, -900, 200)
        t.set_editor_property("parameter_name", "Kleur")
        t.set_editor_property("texture", gras)
        t.set_editor_property("sampler_type", unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
        h = lib.create_material_expression(m, unreal.MaterialExpressionScalarParameter, -900, 400)
        h.set_editor_property("parameter_name", "Helderheid")
        h.set_editor_property("default_value", HELDERHEID)
        c = lib.create_material_expression(m, unreal.MaterialExpressionCustom, -500, 0)
        c.set_editor_property("output_type", unreal.CustomMaterialOutputType.CMOT_FLOAT3)
        # Twee schalen door elkaar tegen zichtbare herhaling; licht = gras in de zon uit de lichtkaart
        c.set_editor_property("code", "float3 a = Texture2DSample(Kleur, KleurSampler, Plek.xy / 200.0).rgb;\nfloat3 b = Texture2DSample(Kleur, KleurSampler, Plek.yx / 1730.0).rgb;\nreturn (lerp(a, b, 0.5) + 0.035) * float3(1.08, 1.09, 1.17) * Helderheid;")
        ing = []
        for n in ("Plek", "Kleur", "Helderheid"):
            i = unreal.CustomInput()
            i.set_editor_property("input_name", n)
            ing.append(i)
        c.set_editor_property("inputs", ing)
        for e, n in ((plek, "Plek"), (t, "Kleur"), (h, "Helderheid")):
            if not lib.connect_material_expressions(e, "", c, n):
                raise RuntimeError("M_Grasland: %s niet verbonden" % n)
        lib.connect_material_property(c, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
        lib.recompile_material(m)
        assets.save_loaded_asset(m)
    a = zet(unreal.StaticMeshActor, unreal.Vector(0, 0, -8), unreal.Rotator(), "Grasland", "Beeld")
    a.set_actor_scale3d(unreal.Vector(1500, 1500, 1))
    c = a.static_mesh_component
    c.set_static_mesh(assets.load_asset("/Engine/BasicShapes/Plane"))
    c.set_material(0, assets.load_asset(pad))
    c.set_collision_profile_name("NoCollision")
    c.set_editor_property("cast_shadow", False)


def textuur_lucht(naam):
    pad = BASIS + "/Texturen/" + naam
    if not assets.does_asset_exist(pad):
        importeer(os.path.join(SRC, "Texturen", naam + ".exr"), BASIS + "/Texturen")
    t = assets.load_asset(pad)
    t.set_editor_property("srgb", False)
    t.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_HDR_COMPRESSED)
    assets.save_loaded_asset(t)
    return t


for id_ in (os.environ.get("FF_MAPS") or "dagbesteding,arena,ziekenhuis").split(","):
    with open(os.path.join(SRC, id_ + ".json"), encoding="utf-8") as f:
        gegevens = json.load(f)
    level(gegevens, materialen(gegevens))
