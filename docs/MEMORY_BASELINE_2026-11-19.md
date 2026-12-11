# Doky memory audit · Phase 1

## Measurement conditions

Passive observation of the already-running local Release build, GlassDock.App PID 13980, on November 19, 2026. The app and its helpers were identified by PID before sampling. The executable ran from the repository Release output. The executable's exact source revision and the desktop activity before the audit were not recorded. Treat this as a warm, occupied-desktop baseline. Cold startup, controlled idle immediately after startup, manual window cycles, and a long soak require separate observations. The process group was no longer running after the five-minute sample. Its reason for exiting was not established.

Memory units below are MiB (1,048,576 bytes). Windows PerfProc supplied working set (WS), resident private working set (PWS), committed private bytes (PB), and thread count. GPU Process Memory supplied dedicated/shared usage summed across adapter instances for the main PID. GPU counters are separate from process counters. Shared pages can appear in multiple processes' working sets. Explorer, DWM, and the diagnostic tools are outside the four-process total.

### Main process

| Elapsed seconds | WS | PWS | PB | Threads | GPU dedicated | GPU shared |
|---:|---:|---:|---:|---:|---:|---:|
| 0 | 287.7 | 90.3 | 180.1 | 76 | 107.9 | 5.3 |
| 30 | 286.8 | 89.4 | 179.2 | 76 | 107.9 | 5.3 |
| 60 | 291.7 | 93.1 | 182.9 | 85 | 107.9 | 5.5 |
| 120 | 290.2 | 91.2 | 180.8 | 80 | 107.9 | 5.8 |
| 180 | 290.7 | 91.7 | 181.7 | 79 | 101.4 | 5.6 |
| 240 | 291.6 | 91.2 | 180.8 | 81 | 101.4 | 5.8 |
| 300 | 293.0 | 92.5 | 182.4 | 79 | 107.0 | 5.6 |

### Separate helper measurements

| Process | PID | WS at 60 s | PWS at 60 s | PB at 60 s | Threads at 60 s | PWS at 300 s |
|---|---:|---:|---:|---:|---:|---:|
| InputHelper | 20884 | 15.1 | 1.5 | 7.6 | 8 | 0.6 |
| Watchdog | 19408 | 35.6 | 8.3 | 11.2 | 9 | 6.2 |
| Doky's Windhawk OSD process | 27256 | 12.2 | 1.2 | 1.8 | 3 | 1.2 |

Combined PWS was approximately 104.1 MiB at 60 seconds and 100.5 MiB at five minutes. Main-process median PWS was 91.2 MiB. If 80 MiB PWS is the acceptance ceiling, the gap is 11.2 MiB at the median. An 80 MB decimal ceiling is 76.3 MiB. An 80 MiB **total WS** ceiling is a different target: at 60 seconds the WS minus PWS difference alone was 198.6 MiB. A safe achievable range after changes has not been measured.

## Managed allocations and retention

Attached the installed dotnet-counters collector for 30 seconds, at three-second intervals, to the existing main process. Last-collection heap size ranged from 17.2 to 19.1 MiB across generations, including fragmentation. GC committed memory ranged from 23.4 to 24.7 MiB; reported fragmentation ranged from 2.3 to 6.6 MiB. Median allocation increment was 1.70 MiB per three seconds, approximately 0.57 MiB/s. Diagnostics can affect allocations, thread counts and JIT activity.

A separate 20-second EventPipe allocation trace attributed 102 sampled allocation ticks by their nearest Doky stack frame. Counts are samples of allocation activity. They do not measure retained bytes, cache occupancy or the number of live objects.

| Nearest stack frame | Ticks | Source finding and next decision |
|---|---:|---|
| InstalledPinReconciler.ReadRegistrations | 19 | The registration scan repeats on a ten-second freshness window or a new pin. Deduplication splits the same registration ID twice per entry. Inspect also produced nine ticks in a registration predicate. Phase 2 can target temporary strings and collection creation without changing scan cadence, freshness, or uninstall evidence. |
| WindowsApplicationIconService.FromHBitmap | 18 | Native extraction created managed pixel buffers. Trace the cache key used at extraction versus retention and invalidation before changing its policy. The trace does not establish which repeat decodes were avoidable. Preserve resolution, alpha, icon changes, and original/custom selection. |
| DokyLiquidGlassSurface.DrawFrame | 11 | Drawing is active on this desktop. The render path reads the captured frame and configures the dock and utility surfaces. Record equivalent viewport, display count, appearance and frame activity when comparing. |
| UtilityGlassSurface.Draw | 10 | Geometry and material effects already have reuse paths. The non-Clear path can construct a material record before the equality check. Verify the active branch and immutable inputs before caching it in Phase 3. |

The same trace included 39 string and 18 byte-array ticks. The type counts and stack counts describe the same samples and cannot be added together. No retained-object graph or per-surface GPU attribution was captured.

## Resource ownership reviewed

| Area | Current ownership and audit decision |
|---|---|
| Startup, monitors and services | MonitorDockCoordinator creates one DokySharedRuntime. Secondary windows share app discovery, badges, radio services, and audio, with separate presentation per display. Music session lifetime follows the pill setting. Preserve this ownership. |
| Rendering and animation | DesktopCaptureSource requests two BGRA8 frames at monitor size. At 1920×1080, two tightly packed frames represent 15.8 MiB of pixel payload before driver overhead. LiquidGlassDrawingTarget reuses its surface and resizes on dimension changes. DesktopGlassBackdrop has explicit disconnect/disposal for masks, geometry, brushes and effects. Review hidden-surface lifetimes before changing any visible surface or capture quality. |
| Icons, previews and media | AdaptiveAppIcon retains the source and a display raster; different DPI and zoom can require different rasters. WindowFrameCache already bounds retained payload to 8 MiB and 16 frames with one concurrent capture. Home search caps retained icon entries at 24. MusicSessionService caps encoded artwork at 4 MiB and MusicControlPill requests a 96-pixel decode. Bounds are not measured occupancy. |
| Home, Settings, Quick Settings and utility pages | Home intentionally survives dismissal; query rows are cleared and stale work is guarded by session identity. Settings releases the owned window on close. Utility popup close disposes panel, animation and host resources and detaches content. Grid/individual, Wi-Fi and Bluetooth transitions need matched open/close samples to distinguish reusable UI from retained closed instances. |
| Background activity | Application discovery has a roughly three-second reconciliation wait. The coordinator has a one-second topology/status tick and an enabled-only 33 ms native brightness lease tick. Hover rendering has start/stop gates. A zero System.Runtime timer count does not include WinUI dispatcher timers, native waits or capture callbacks. |
| Native and helper processes | Shell icon extraction has handle/COM cleanup paths; preview captures own frame pools, sessions and a device. InputHelper, Watchdog and the OSD host have separate process lifetimes. Preserve fail-open behavior, recovery, and native volume/brightness suppression. Process counters alone cannot establish the absence of native or managed leaks. |

## Verification boundaries and next phase

No application build, launch, automated test, forced collection or working-set trim was performed. No product code changed. The prior November 13 report was a different run and is not a matched before/after comparison.

For Phase 2, start with measured pin registration and matching allocations. Check unchanged pin order and identity, renamed or moved apps, duplicate registrations, and delayed uninstall confirmation. Repeat the same counters and allocation tracing after manual verification, using the same Release configuration, saved settings, monitor topology, pin set and desktop workload. Judge steady RAM using a separate **unprofiled** idle series as well. A lower allocation rate can coexist with identical private working set.

For later acceptance, capture cold start and 60 seconds after launch, a longer undisturbed idle interval, and private memory before and after repeated user-operated Home, Settings, Grid, Wi-Fi and Bluetooth cycles. Record equal settling times, process IDs, helper metrics, and GPU counters. Those scenarios remain open under the passive-only instruction.

## Phase 6 final review

| Phase | Changes in source | Expected effect |
|---|---|---|
| 1 | Recorded warm-process Windows counters and sampled managed allocations. | Established a 91.2 MiB median private working set for the main process. |
| 2 | Deduplicated installed-pin registrations from fields already available during the scan. Matched pins without materializing match arrays and reused each pin's parsed directory. | Fewer temporary strings and collections during registration scans and matching. |
| 3 | Reused resolved utility backdrop inputs, passed highlight intensity without copying materials, removed per-frame utility enumeration overhead, and skipped draw requests while inactive. Disposed renderers release utility and callback references. | Less allocation and dispatcher traffic. Existing visible backdrop and capture resources still account for memory. |
| 4 | Home reads the shared snapshot and subscribes while visible. Permanent disposal detaches preview and utility timer handlers. Home uses system-color notifications and rechecks Windows contrast on opening after its contrast listener crashed on this machine. | Removes Home's second continuously updated collection and limits idle callbacks. Retained Home remains reusable. |
| 5 | Sized the InputHelper identity lookup buffer on demand, removed Bluetooth endpoint polling arrays, and disposed the Watchdog's temporary process wrapper. | Smaller temporary buffers, fewer polling allocations, and deterministic wrapper cleanup. |

Phase 6 changes this report only. The source review found no additional reduction in retained idle memory that could be attributed and applied safely within the available evidence. In particular, releasing Home's backdrop on hide would reconnect its Composition graph on reopening, which can display the fallback while the graph initializes. Cache caps and capture resources protect existing preview quality and responsiveness. Profile occupancy and reopening before changing those policies.

### Remaining costs and what would verify them

- **Composition and capture.** The monitor capture pool, WinUI visuals, live effect graphs, and backdrop resources are present when their features need them. Measure matched display topology and appearance, and record GPU counters separately. Capture-surface byte estimates cannot be subtracted from main-process private working set.
- **Retained application and media data.** The shared dock snapshot, search index after first use, decoded dock assets, preview cache, and current artwork have different owners and lifetimes. The preview cache holds up to 8 MiB of frame payload, Home's loaded search-icon dictionary caps at 24 entries, and encoded artwork caps at 4 MiB per load. These are limits. Actual occupancy and private page residency are unknown.
- **Background activity and interop.** The shared coordinator runs the native brightness lease and topology/status tracking. App discovery continues to support pin, window, and icon updates. Phase 1 sampled shell bitmap conversion, but neither cache misses by identity nor retained icon bytes were attributed. Keep suppression, input ownership, and recovery behavior in place while tracing these paths.
- **Windows and callbacks.** Glass Home retains its dashboard for fast reopening and clears search results on dismissal. Settings and utility close paths release their owned effects and handlers. Repeated manual cycles are needed to distinguish stable warmed resources from accumulation.

### Acceptance and remaining distance

The only measured baseline is the warm Phase 1 series. At its 60-second sample the main process used 93.1 MiB private working set. InputHelper, Watchdog, and Windhawk used 1.5, 8.3, and 1.2 MiB respectively, for approximately 104.1 MiB combined. The five-minute sample was 92.5 MiB main and 100.5 MiB combined. The 91.2 MiB main median was 11.2 MiB above the 80 MiB ceiling and 31.2 MiB above the 60 MiB lower end. The current distance and achieved range require post-change runtime measurements. The upper end remains plausible but unproven. The audit does not establish a path to steady 60 MiB with all existing visual features.

For manual acceptance, record process identity, Release version, pinned apps, monitors/DPI, appearance, and active utilities. Sample main and helpers separately before interactions, after 60 seconds and five minutes, and after extended idle. Repeat Settings, Home with search, Quick Settings, and dock preview interactions with matched counts and settling time. Check all four appearance modes, keyboard and elevated-window activation, Bluetooth and Wi-Fi, Airplane Mode, Energy Saver, DND, Music, native volume/brightness suppression, and taskbar recovery on exit. Record private bytes and GPU usage beside private working set so a lower value in one counter can be interpreted correctly.
