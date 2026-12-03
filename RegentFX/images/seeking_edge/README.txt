Seeking Edge / 追踪之刃 — native sword attachment

Artwork
The five-spike design and iris are derived from the original Seeking Edge card.
The shell, lids and spikes use the adjacent bowed section of the original
sovereign_blade_hilt texture; the curled grip is excluded. Original art: Mega Crit.
The iris retains its original base colors. The spherical center, mirrored thick
long spikes and twelve-degree opening follow the local authoring design.
These files contain local card/guard artwork derivatives. The complete sword,
original motion and particle animation are supplied by the game at runtime.
Below 60 damage the two long spikes stay straight; native Hilt2 visibility switches
them to symmetric curved spikes at 60 and above, during the same Forge call.
The large-form seam surface reuses Hilt2's exact texture placement, extending
its leading painted band across the full crossguard-to-curved-spike gap and
beneath the eye rim. Coverage follows each curved spike section, with the native
alpha contour and a feathered join toward the grip. Spikes and the eye rim sit
in front of the patch. It scales with both 60- and 200-damage native forms.
This custom surface covers the beam; original light nodes stay intact.

Version 0.5.12 adds the corresponding native-texture join to the ordinary form.
The Hilt texture is registered using the inverse of the real eye attachment,
with its original contour, scale and paint preserved. No extension is needed
because this guard already overlaps the eye. Its grip-side edge fades across
authoring y=280..312, moving the material boundary away from the bright root.
The guard overlay and eye share the existing 0.55 light response. Advanced
textures, iris, animation masks and shaders remain byte-for-byte unchanged.
The join is baked into the existing ordinary atlases; no extra texture, node,
viewport, draw pass or per-frame computation is added.

Native-layout pixel budget (1920 x 1080)
Measured worst case: native Forge(200), including the 1.2x scale overshoot.
Source-to-screen scale: 0.38016003 pixel per authoring unit at 1080p.
Full source rectangle: 1024 x 512 -> 389.28 x 194.64 screen pixels along its axes.
Central animation crop: 256 x 256 -> 97.32 x 97.32 screen pixels.
Chosen density: 0.46875 -> 23.3% sampling headroom at the maximum native scale.
The game's native hilt textures remain unchanged (450 x 360 / 555 x 637).
The eye's original geometry is preserved by the Surface scale of 2.13333333.

eye_static.png:       480 x 240; static five spikes and base shell.
eye_frames.png:       480 x 720; 4 x 6 grid, 120 x 120 per central-eye cell.
eye_static_advanced.png: 480 x 240; curved spikes and large-guard seam surface.
eye_frames_advanced.png: 480 x 720; matching animated center and curved roots.
aperture_frames.png:  480 x 720; matching eye-opening masks.
iris_idle.png:        120 x 120; separate original-color pupil.
iris_attack.png:      120 x 120; enlarged pupil used only for native sword attack.

Cells 0..20 are eyelid openness 0..1 in 0.05 steps; cell 21 is the attack brow.
The last two cells are unused. The shader blends adjacent idle cells and clips
the continuously moving pupil against the corresponding aperture mask.
Source crop origin is (368,416); static crop origin is (0,256).
Assets are regenerated directly from unchanged authoring sources, with lossless
imports and no mipmaps. Pixel count is 43.75% lower than the prior 2K budget.
RGBA8 upper bound: 4.944 MiB shared texture storage (excluding driver overhead).
Materials are per-eye; the loaded textures are shared by Godot's resource cache.

Lighting
SeekingEdgeLight reads the original Spikes, Spikes2, light_small2 and ForgeSparks
from the same World2D and particle simulation in a 384 x 192 light-only viewport.
It temporarily adds a reference-counted culling bit and restores it on disable
or exit. Original colors, textures, materials, emission, order and timing stay
unchanged. Only the custom eye's shader softens the sampled light and applies
dark-surface absorption uniformly, including to the separately colored iris.
Version 0.5.11 keeps the spatially softened native blue/white color and timing,
with a 0.55 response coefficient and exponential highlight rolloff instead of
hard additive clipping. This coefficient is not a percentage of final brightness.
Both ordinary and advanced forms share the shader. Base textures, iris colors
and native light nodes are unchanged. EyeLightProbe compares unlit / v0.5.10 /
current material against identical captured native light, for 17/60/200 forms.
The browser authoring response has not been changed by this game-side adjustment.

Integration
PowerFx registration provides the regular preload and power settings toggle.
SeekingEdgePatch attaches one controller per native sword, with visibility gated by the owner settings.
First appearance waits for native Forge and the actual orange BladeGlow, then
fades the entire eye in over 0.12 seconds for both new and existing swords.
Power application alone does not show the eye early. Further forging preserves
the already visible eye; the native glow, animation and their interruption rules
are unchanged. Attack does not cancel native forge glow; another Forge restarts it.
Only NSovereignBladeVfx.Attack / CleanupAttack change attack expression.
No AttackCommand patch, damage patch, global game RNG, or game balance changes.

Validation
The local game test plays Seeking Edge, StrikeRegent and SovereignBlade, checks
three enemy gaze targets, blinks, no blink during native sword attack, 17 damage
to each enemy, 59/60/200/17 form switching in the native Forge call, preserved
appearance alpha, large-hilt visibility and disable/re-enable cleanup.
Live multiplayer has not been exercised; the local-owner gate follows the
repository's existing constant-power effect convention.
