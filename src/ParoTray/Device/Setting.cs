namespace ParoTray.Device;

// Paro Aurora. Profile selection and sleep use page 0, sensor options page 1.
// Bit 7 distinguishes a read from a write.
// Aurora calls 0x0B "HyperMode" internally; 0x13 controls the separate 20K FPS option.
// High byte = page, low byte = write command. Debounce and LOD share 0x08.
internal enum Setting
{
    Profile = 0x005,
    Sleep = 0x007,
    Debounce = 0x008,
    Rate = 0x100,
    Dpi = 0x101,
    Stage = 0x102,
    AngleSnap = 0x104,
    Lod = 0x108,
    Sync = 0x109,
    Ripple = 0x10a,
    Mode = 0x10b,
    Tracking = 0x113,
}
