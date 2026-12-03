// Both the disk and ribbon use the same screen-pixel antialiasing boundary.
float orb_coverage(float distance_from_edge) {
    float aa = max(fwidth(distance_from_edge), 0.000001);
    return 1.0 - smoothstep(-aa, 0.0, distance_from_edge);
}

// The disk is drawn afterward with source-over blending. Preserve a complete
// material's alpha through the joint, including translucent rear-layer disks:
// A*C + A*(1-C)/(1-A*C)*(1-A*C) == A. Simply cutting a second soft hole loses
// coverage; drawing the whole ribbon under a translucent disk brightens it.
float orb_underlay(float coverage, float opacity) {
    return (1.0 - coverage) / max(1.0 - opacity * coverage, 0.000001);
}
