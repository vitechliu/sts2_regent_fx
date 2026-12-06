extends Node2D

func _ready() -> void:
    # The shipped sprite enters combat on its fifth pose.
    var player: AnimationPlayer = $AnimationPlayer
    player.play(&"cast")
    player.seek(4.0 * player.get_animation(&"cast").step, true)
