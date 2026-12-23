# Ouzen organizer engine

The Desktop Organization section embeds the actual PecoFence engine from
https://github.com/osama2005/PecoFence, pinned to source commit
`293686b71287668875d2af5270d228d862067ecf` (Arabic stable 0.5.7), itself based
on https://github.com/DayuanJiang/PecoFence. The original project is Apache-2.0.
The adjacent embedded.patch records the Ouzen modifications to that exact source.
The complete source can be reconstructed by running `git apply --unidiff-zero embedded.patch` on that exact commit.
The upstream LICENSE, NOTICE, and third-party notices accompany each engine binary.

The changes isolate settings and logs, use an Ouzen-only IPC pipe, retain the
original mutual exclusion with standalone PecoFence, require the owning Ouzen
core process, and stop gracefully when Ouzen stops. PecoFence's independent
startup, usage statistics, updater, and automatic plugin checks are disabled.
Plugin browsing/install remains an explicit user action. File operations
initiated by the user in a native fence retain the original PecoFence semantics.
