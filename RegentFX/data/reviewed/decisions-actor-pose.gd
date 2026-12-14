extends RefCounted
# Pose-only mirror. Native callables stay in GDScript: marshaling Spine's
# CallableCustom through C# loses their identity and prevents correct cleanup.
var source: Node2D
var mirror: Node2D
var skeleton
var original
var bones: Array
var source_bones: Array
var slots: Array
var source_slots: Array
var events: Array = []

func _init(actor: Node2D, copy: Node2D):
    source = actor
    mirror = copy
    original = source.get_skeleton()
    skeleton = mirror.get_skeleton()
    source_bones = original.get_bones()
    bones = skeleton.get_bones()
    source_slots = original.get_slots()
    slots = skeleton.get_slots()
    mirror.world_transforms_changed.connect(copy_pose)

func owned(wrapper):
    if wrapper == null: return null
    # Only detach the observer added by THIS newly queried wrapper. Keep its
    # native attachment pointer intact so its destructor releases its reference.
    for link in wrapper.get_incoming_connections():
        var signal_ref: Signal = link.signal
        if signal_ref.get_name() == &"_internal_spine_objects_invalidated":
            var owner = signal_ref.get_object()
            if owner.is_connected(signal_ref.get_name(), link.callable):
                owner.disconnect(signal_ref.get_name(), link.callable)
    return wrapper

func copy_pose(_sprite):
    # Read the actor. Apply animation data ONLY to our destination skeleton;
    # this preserves clipping draw order without advancing native play/events.
    var state = source.get_animation_state()
    skeleton.set_slots_to_setup_pose()
    for i in range(state.get_num_tracks()):
        var track = owned(state.get_current(i))
        if track == null: continue
        var animation = owned(track.get_animation())
        if animation == null: continue
        var time: float = track.get_animation_time()
        animation.apply(skeleton, time, time, track.get_loop(), events, 1.0, 2, 0)
        events.clear()
    skeleton.set_color(original.get_color())
    for i in range(bones.size()):
        var target = bones[i]
        var current = source_bones[i]
        target.set_a(current.get_a())
        target.set_b(current.get_b())
        target.set_c(current.get_c())
        target.set_d(current.get_d())
        target.set_world_x(current.get_world_x())
        target.set_world_y(current.get_world_y())
        target.set_active(current.is_active())
    for i in range(slots.size()):
        var attachment = owned(source_slots[i].get_attachment())
        slots[i].set_attachment(attachment)
        slots[i].set_color(source_slots[i].get_color())
        # All kinds are exposed as SpineAttachment, including deformed meshes.
        if attachment != null: slots[i].set_deform(source_slots[i].get_deform())

func release():
    if is_instance_valid(mirror) and mirror.world_transforms_changed.is_connected(copy_pose):
        mirror.world_transforms_changed.disconnect(copy_pose)
    for list in [bones, source_bones, slots, source_slots]:
        for wrapper in list: owned(wrapper)
        list.clear()
    events.clear()
    skeleton = null
    original = null
    source = null
    mirror = null
