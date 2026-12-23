"""Zet de in code gebouwde map om naar een bewerkbaar level: /Game/Maps/Dagbesteding.

Draaien via Scripts/Map-opnieuw-maken.bat.
LET OP: bestaat het level al, dan stopt dit script, tenzij FF_BAKE_OVERWRITE=1.
Overschrijven gooit je eigen aanpassingen weg; er gaat wel eerst een kopie van
Content/Maps naar Saved/MapBackups.
"""
import os
import shutil
import time

import unreal

MAP = "/Game/Maps/Dagbesteding"
MAT_DIR = "/Game/Maps/Materials"
FLOORS = {"vinyl", "carpet", "tiles", "toilet", "planks"}
WALLS = {"wall", "wall_out", "frame", "skirting"}
OUTSIDE = {"grass", "asphalt", "pavement", "line_white", "shed", "shed_blue", "container", "bush", "leaves",
           "trunk", "fence", "teal", "tire", "car_white", "car_grey", "car_black", "car_red"}

assets = unreal.EditorAssetLibrary
levels = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)


def folder_for(mat, loc):
    if mat in FLOORS:
        return "Vloeren"
    if mat in WALLS:
        return "Muren"
    if mat == "ceiling":
        return "Plafond"
    if mat == "lamp":
        return "Licht/Armaturen"
    if mat in OUTSIDE:
        return "Buiten"
    # Gemengde materialen (hout, staal): binnen het gebouw = meubels.
    inside = -2580 <= loc.x <= 2580 and -1042 <= loc.y <= 1350
    return "Meubels" if inside else "Buiten"


def spawn(cls, loc, rot, label, folder):
    a = actors.spawn_actor_from_class(cls, loc, rot)
    if not a:
        raise RuntimeError("Kon %s niet plaatsen" % label)
    a.set_actor_label(label)
    a.set_folder_path(folder)
    return a


def copy_props(src, dst, names):
    for n in names:
        dst.set_editor_property(n, src.get_editor_property(n))


def prepare_level():
    if assets.does_asset_exist(MAP):
        if os.environ.get("FF_BAKE_OVERWRITE") != "1":
            raise RuntimeError("Level bestaat al; niets gewijzigd. Zet FF_BAKE_OVERWRITE=1 om te overschrijven.")
        src = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_content_dir()), "Maps")
        dst = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_saved_dir()),
                           "MapBackups", time.strftime("%Y-%m-%d_%H%M%S"))
        shutil.copytree(src, dst)
        unreal.log("[bake] kopie van de oude map: " + dst)
        if not levels.load_level(MAP):
            raise RuntimeError("Kon het bestaande level niet openen")
        actors.destroy_actors(actors.get_all_level_actors())
    elif not levels.new_level(MAP):
        raise RuntimeError("Kon geen nieuw level maken")


def make_material(name, color, parent):
    path = MAT_DIR + "/MI_" + name
    if assets.does_asset_exist(path):
        mi = assets.load_asset(path)
    else:
        mi = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            "MI_" + name, MAT_DIR, unreal.MaterialInstanceConstant, unreal.MaterialInstanceConstantFactoryNew())
    lib = unreal.MaterialEditingLibrary
    lib.set_material_instance_parent(mi, parent)
    lib.set_material_instance_vector_parameter_value(mi, "Color", color)
    lib.update_material_instance(mi)
    if not assets.save_loaded_asset(mi, False):
        raise RuntimeError("Kon materiaal %s niet opslaan" % name)
    return mi


def main():
    prepare_level()
    parent = assets.load_asset("/Engine/BasicShapes/BasicShapeMaterial")
    builder = actors.spawn_actor_from_class(unreal.FFMapBuilder, unreal.Vector(), unreal.Rotator())
    builder.build_now()

    mats, counts, expected = {}, {}, 0
    for ism in builder.get_components_by_class(unreal.InstancedStaticMeshComponent):
        # Naam = ISM_<vorm>_<materiaal>_<botsing>, zie AFFMapBuilder::GetIsm
        shape, rest = ism.get_name()[4:].split("_", 1)
        mat, solid = rest.rsplit("_", 1)
        if mat not in mats:
            mats[mat] = make_material(mat, ism.get_material(0).get_vector_parameter_value("Color"), parent)
        expected += ism.get_instance_count()
        for i in range(ism.get_instance_count()):
            t = ism.get_instance_transform(i, True)
            t = t[1] if isinstance(t, tuple) else t
            counts[mat] = counts.get(mat, 0) + 1
            a = spawn(unreal.StaticMeshActor, t.translation, t.rotation.rotator(),
                      "%s_%03d" % (mat, counts[mat]), folder_for(mat, t.translation))
            a.set_actor_scale3d(t.scale3d)
            c = a.static_mesh_component
            c.set_static_mesh(ism.static_mesh)
            c.set_material(0, mats[mat])
            c.set_collision_profile_name("BlockAll" if solid == "1" else "NoCollision")

    lamps = builder.get_components_by_class(unreal.PointLightComponent)
    for i, src in enumerate(lamps):
        a = spawn(unreal.PointLight, src.get_world_location(), unreal.Rotator(), "Lamp_%02d" % (i + 1), "Licht")
        c = a.point_light_component
        c.set_mobility(unreal.ComponentMobility.MOVABLE)
        copy_props(src, c, ["intensity_units", "intensity", "light_color", "attenuation_radius", "cast_shadows"])

    src = builder.get_components_by_class(unreal.DirectionalLightComponent)[0]
    sun = spawn(unreal.DirectionalLight, unreal.Vector(0, 0, 1500), src.get_world_rotation(), "Zon", "Licht")
    c = sun.get_component_by_class(unreal.DirectionalLightComponent)
    c.set_mobility(unreal.ComponentMobility.MOVABLE)
    copy_props(src, c, ["intensity", "light_color", "atmosphere_sun_light", "cast_shadows"])
    spawn(unreal.SkyAtmosphere, unreal.Vector(), unreal.Rotator(), "Lucht", "Licht")

    old = [a for a in actors.get_all_level_actors() if isinstance(a, unreal.PostProcessVolume)]
    ppv = spawn(unreal.PostProcessVolume, unreal.Vector(), unreal.Rotator(), "Belichting", "Licht")
    copy_props(old[0], ppv, ["unbound", "settings"])

    starts = 0
    for team in (1, 2):
        for i, t in enumerate(unreal.FFMapBuilder.get_spawns(team)):
            a = spawn(unreal.PlayerStart, t.translation, t.rotation.rotator(),
                      "Team%d_%02d" % (team, i + 1), "Spawns/Team %d" % team)
            a.set_editor_property("player_start_tag", "Team%d" % team)
            starts += 1
    t = unreal.FFMapBuilder.get_spectator_start()
    a = spawn(unreal.PlayerStart, t.translation, t.rotation.rotator(), "Toeschouwer", "Spawns")
    a.set_editor_property("player_start_tag", "Spectator")

    actors.destroy_actors(old + [builder])
    placed = sum(counts.values())
    if placed != expected or starts != 24:
        raise RuntimeError("Aantallen kloppen niet: %d/%d blokken, %d spawns" % (placed, expected, starts))
    if not levels.save_current_level():
        raise RuntimeError("Level opslaan mislukt")
    unreal.log("[bake] KLAAR: %d blokken, %d materialen, %d lampen, %d spawns" % (placed, len(mats), len(lamps), starts))


main()
