extends MeshInstance2D

func _ready() -> void:
    if OS.get_environment("REGENTFX_LAYERED_FIXED") == "1":
        return
    var random := RandomNumberGenerator.new()
    random.randomize()
    set_instance_shader_parameter("spark_rotation", deg_to_rad(random.randf_range(-1.25, 1.25)))
