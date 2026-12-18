# What is in the source tree?

The release ZIP pairs these local launcher and patch sources with the licensed
ARM64 toolkit from the preceding public RG DS port (not with the game or Unity's
prebuilt player). See `SOURCES.lock`, `port/silksong/licenses/`, and the
`SOURCE.txt` for the companion Mono bridge. The toolkit binaries are omitted
from this Git source tree; upstream build scripts and panel patches accompany
their source references. PortMaster downloads and prepares the required Unity
player from its official installer locally on the owner’s device. That player,
the retail game files, and the generated APK are never committed here.

On Linux, `python3 tests/test-flow.py` checks the launcher against an isolated mock
PortMaster runtime, including auto start, failure, no repeat setup, and save paths.
The device ZIP, not this source folder, should be installed normally.
