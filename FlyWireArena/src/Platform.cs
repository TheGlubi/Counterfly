using System;

namespace FlyWireArena {
// Linux and macOS run the same build under Mono (see linux/). Windows code paths stay unchanged.
internal static class Platform {
    public static readonly bool Mono=Type.GetType("Mono.Runtime")!=null;
}
}
