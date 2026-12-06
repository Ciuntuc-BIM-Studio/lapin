# Native libraries

`osx-arm64/libmanifoldc.dylib` — the C API of [manifold](https://github.com/elalish/manifold)
**v3.2.1** (Apache License 2.0), with Clipper2 (Boost Software License 1.0) linked in
statically; no other dependency than the system's. It computes the engine's booleans
(`Lapin.Booleans`).

Rebuild it from source with `node scripts/build-manifold.mjs` (needs git, cmake and a C++
compiler; on Linux g++, which links the library, and the static C++ runtime, `libstdc++.a`, because the library links libstdc++ and libgcc statically: on Fedora, RHEL, AlmaLinux and Rocky that is the `libstdc++-static` package, from the CRB repository on the RHEL family). macOS, Linux and Windows are wired. Linux builds `linux-x64/libmanifoldc.so`, or `linux-arm64/libmanifoldc.so` on an arm64 machine (neither committed: the engine's build on a Linux x64 or arm64 machine makes it when it is missing, `Lapin.Booleans.csproj`, so the engine and its tests never run there without booleans; CI and `scripts/build-linux-docker.sh` make it first and keep it in a cache) and Windows `win-x64/manifoldc.dll` (from a Visual Studio x64 developer prompt). `win-x64/manifoldc.dll` is committed since 27.10.2026, so a Mac can build the Windows edition (`pnpm build:product lapin --target windows`, docs/release-windows.md); it came out of that day's Windows build, links the C runtime statically and needs only KERNEL32.
