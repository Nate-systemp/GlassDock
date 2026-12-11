# Doky Hub application grid

Doky Hub shows installed applications that match dock entries first, followed by other installed applications sorted by name. It flattens dock stacks and removes duplicate registrations using application identity, executable and arguments, launch target, and display name with normalized whitespace and case. Repeated display names occupy one tile. Dock metadata supplies icons and running windows only when a registered application's identity or target matches; orphaned pins and arbitrary running windows do not add catalog entries. Search and the existing nine-column, three-row pages cover the list. Full pages contain 27 apps; the final page or a filtered result can contain fewer.

Application discovery reuses Windows Shell AppsFolder and application shortcuts in the user and common Start Menu Programs directories. Web links, unresolved shortcuts without application identities, and known executable targets that no longer exist are excluded. Portable apps without Shell registration or a Start Menu shortcut are outside this catalog. Discovery and icon loading run on an STA worker each time Hub opens; closing Hub cancels outstanding discovery. Application names publish before icon loading completes. An icon failure preserves its application entry. Installed applications retain their Shell or shortcut launch targets and do not become dock pins.

Hub opening no longer waits indefinitely for a backdrop-ready event. Loaded content queues the opening frames independently; a 750 ms UI timer reveals the window if the frame callback does not arrive. Restoring a minimized opening window also completes its visibility transition. Rendering failures during the optional entrance animation restore visible content.

## Follow-up inspection on 2026-11-24

Read-only Shell inspection found duplicate Doky registrations and a Java web-help link among AppsFolder entries. The former ID-only deduplication could not collapse aliases from Shell, shortcuts, and dock entries. Source inspection also found that native window opacity remained zero until backdrop readiness and two frame callbacks arrived, with no timeout. These mechanisms were patched; runtime resolution of the reported intermittent symptom remains unverified. Regression cases were added for aliases, repeated names, stale pins, and installed launch-target ownership. No builds or tests were run for this follow-up, per the user's instruction.

## Validation on 2026-11-24

Before the user's instruction to stop builds and tests, the two catalog regression tests passed, and a live catalog probe found 268 unique applications with 267 icons in 11.7 seconds, with no discovery warning. Cancellation passed. An isolated Release app build completed with zero warnings and errors. The normal validation script hit a DLL lock held by the running Doky process. Broader suites reported failures outside the new catalog tests; a clean full-suite result is not established. No live Hub visual or application-launch check was performed.

No further builds or tests are authorized by the user's latest instruction.
