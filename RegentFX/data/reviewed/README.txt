Regent reviewed effects — local integration, 2026-12-03

Game release 0.5.14 adds Seeking Edge, Neutron Aegis and Convergence only.
Bombardment is deferred: no card registration, game patches or preloading.
Its source/assets below remain local authoring inputs, excluded from the PCK.

Neutron Aegis: playing the card latches the orbital visual for the current
combat. Block and PlatingPower reaching zero do not cancel it. The card's
effect setting hides/restores it; combat end disposes the layers.
Rear tracks remain above the battle background and below the actor/black hole.
The original StarRingController is unchanged.
Owner following uses the same NCreature global transform and Visuals scale as
StarRingController, without reading a skin's throne or finger bones. Appearance
replacements do not require rebinding. Orbital breathing remains in effect-local
space; no Regent-specific throne animation is imposed on other skins.
The ball and ribbon share orb-coverage.gdshaderinc. Ribbon underlay compensates
for the subsequent translucent ball's source-over blend: no independent soft
cutout at the joint. GPU coverage tests include fractional positions and rear
opacity. Uniform names and materials are cached on these additional nodes.

Convergence: the accepted 2.5-second authored paths, sparse star particles
and phase timings are sampled mathematical data, not a recorded video.
The finger gesture was aligned during authoring; runtime does not read index_l3.
The effect follows the owner's current transform and visual scale each frame,
including position/scale changes while the ribbons are in flight.
The front and rear passes wrap outside the existing persistent effects.
Playing Convergence does not grant the Neutron Aegis visual.
Two ribbon meshes reserve 5,256 vertices each, two particle meshes reserve
306 each (49 particles plus two heads). Mesh arrays total 400,464 bytes,
down from 1,199,232; the visual curves/particles themselves are unchanged.

Bombardment: one cyan native projectile, two animated lunar rings, 6/4/3
randomized fan meteors, End of Days flame history and cyan ground impact.
Small meteors draw behind actors; flame draws behind the native hit flash.
The native projectile, anticipation, weapon/star attack, impact and sound stay
intact. Additions read the native projectile's position/visibility to follow
its timing. No native alpha/material, wait duration, damage timing, targeting,
cost, power amount or automatic-play behavior is modified.
The cosmetic seed never consumes the gameplay RNG.

Asset provenance:
- orb.json.br: original Defect Frost inner_core breathing and Glass speck
  animation curves, sampled from the workbench's extracted Spine rig.
- Native orb atlas: res://animations/ui/combat/orbs/defect_orbs.png, 253 x 267.
  Runtime shares the game's texture; the extracted authoring copy is not packed.
- meteor-core.png: existing EndPrograms-beta texture, 384 x 192 pixels.
- bombardment.json.br and bomb-*.gdshader: optimized MoreNecrobinderAnimations
  EndPrograms-beta renderer, with the original Bombardment cyan LUT.
- lunar-ring.gdshader: reviewed workbench bright-arc isolation and perspective;
  uses the mod's existing lunar_blast_1 sequence (23 frames, 500 x 500).
- glow/star_trail: the existing RegentFX textures, shared with the star effect.

These reviewed controllers use shared textures and fixed mesh arrays.
The existing PreloadEffects entry preloads all Neutron and Convergence textures
and shaders, including the shared glow and ribbon-edge shader. First-use fallback
uses the same cache when preloading is disabled; it creates no second manager.
Neither Neutron nor Convergence reads assets, generates textures, plays video,
or uses a SubViewport per frame. Seeking Edge separately uses one 384 x 192
light-only SubViewport per visible sword; see its own image README for costs.
Display sizes use the game's 1920 x 1080 logical canvas and are verified in
an actual 2560 x 1440 viewport; no new full-screen texture sheets are needed.

Workspace tools: tools/regent/integration/export-reviewed.mjs regenerates the
mathematical data; build.ps1 builds the DLL and filtered resource PCK; run.ps1
verifies real card plays in an isolated game profile. Selected captures and
verification.json are under animation-source/regent/review/game-integration.
three-effects-audit.json records the unchanged local manager baseline, texture
sizes, managed CPU samples and limits of those measurements. GPU time is not
measured by the managed-method profiler.
