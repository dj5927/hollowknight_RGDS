# Hollow Knight RG DS authored companion
This optional contribution source is not a PC game builder. Players use the single Ports menu on the handheld.
Run python3 build_companion.py with the original, user-owned Hollow Knight_Data/Managed path and a new output folder. It compiles two authored C# assemblies with a locally installed .NET SDK, using retail assemblies only as references and never copying them. Update the release payload hashes after an intentional source rebuild.
The on-device build operates on the player's copy using portmaster-unity. See the source lock and the port license notices; the source directory contains no game, donor, Unity proprietary player or modified retail DLL.
