extends SceneTree
var text_directory: String
var pack_failed=false
var packed_paths={}
# Only our local additions are excluded. Keep all original Omnistar resources
# and sequence-frame mappings intact, even when their contents are identical.
const LOCAL_EXCLUSIONS=[
    "res://RegentFX/data/reviewed/defect_orbs.webp",
    "res://RegentFX/data/reviewed/meteor-core.png",
    "res://RegentFX/data/reviewed/bombardment.json.br",
    "res://RegentFX/data/reviewed/bomb-core.gdshader",
    "res://RegentFX/data/reviewed/bomb-far.gdshader",
    "res://RegentFX/data/reviewed/bomb-impact.gdshader",
    "res://RegentFX/data/reviewed/bomb-spark.gdshader",
    "res://RegentFX/data/reviewed/lunar-ring.gdshader",
    "res://Scripts/Vfx/Cards/Bombardment.cs",
    "res://Scripts/Vfx/Reviewed/BombardmentFlight.cs",
    "res://Scripts/Vfx/Reviewed/EffectQuad.cs",
    "res://Scripts/Vfx/Reviewed/EndEmissionBatch.cs",
    "res://Scripts/Vfx/Reviewed/EndMeteor.cs",
    "res://Scripts/Vfx/Reviewed/EndRibbon.cs",
    "res://Scripts/Vfx/Reviewed/ActorPose.cs",
]
# Resource-only mod pack. The matching managed DLL is built by dotnet separately.
func _initialize():
    var args = OS.get_cmdline_user_args()
    text_directory=args[0].get_base_dir().path_join("pack-text")
    DirAccess.make_dir_recursive_absolute(text_directory)
    var pack = PCKPacker.new()
    var error = pack.pck_start(args[0])
    if error != OK: push_error("Cannot create pack: " + str(error)); quit(1); return
    for path in ["res://RegentFX", "res://Scripts"]:
        add_tree(pack,path)
    error = pack.flush()
    print("REGENT_RESOURCE_PACK ", error)
    quit(0 if error == OK and not pack_failed else 1)
func add_file(pack,resource_path,input):
    if packed_paths.has(resource_path): return
    packed_paths[resource_path]=true
    var error=pack.add_file(resource_path,input)
    if error != OK:
        pack_failed=true
        push_error(resource_path + ": " + str(error))
func add_tree(pack,path):
    if path == "res://RegentFX/banks":
        for file in ["RegentFx.bank", "GUIDs.txt"]:
            var source=path.path_join(file)
            add_file(pack,source,source)
        return
    for file in DirAccess.get_files_at(path):
        var source=path.path_join(file)
        # Exclude imports before walking their destinations, so neither the
        # copied atlas nor an inactive draft's compressed texture gets packed.
        if source.trim_suffix(".import").trim_suffix(".uid") in LOCAL_EXCLUSIONS: continue
        if file.ends_with(".tmp"): continue
        # Runtime uses the imported texture. Do not ship both the source image
        # and its compressed texture, nor unrelated editor-cache files.
        if FileAccess.file_exists(source+".import"): continue
        if file.ends_with(".import"):
            if not FileAccess.file_exists(source.trim_suffix(".import")): continue
            var config=ConfigFile.new()
            if config.load(source) != OK:
                pack_failed=true
                push_error("Cannot read import mapping: " + source)
                continue
            var imported=config.get_value("deps","dest_files",[])
            if imported.is_empty():
                pack_failed=true
                push_error("Missing imported resource: " + source)
                continue
            for resource_path in imported: add_file(pack,resource_path,resource_path)
        var input=source
        if file.get_extension() in ["tscn","tres"]:
            # Portable mod resources resolve their explicit res:// paths.
            # Editor UIDs belong to a different pack's cache in the game.
            var regex=RegEx.new()
            regex.compile(' uid="uid://[^"]+"')
            var text=regex.sub(FileAccess.get_file_as_string(source),"",true)
            input=text_directory.path_join(source.md5_text()+"."+file.get_extension())
            var writer=FileAccess.open(input,FileAccess.WRITE)
            writer.store_string(text)
            writer.close()
        add_file(pack,source,input)
    for folder in DirAccess.get_directories_at(path): add_tree(pack,path.path_join(folder))
