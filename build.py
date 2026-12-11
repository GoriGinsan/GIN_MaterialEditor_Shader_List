r"""Build GIN MaterialEditor Shader List.

One DLL for both Koikatsu (KK) and Koikatsu Sunshine (KKS). It references only
BepInEx, HarmonyX, UnityEngine and UnityEngine.UI, and is compiled against KK's
Unity 5.6 assemblies with the .NET Framework 3.5 compiler; KKS (Unity 2019.4)
loads it through UnityEngine.dll's type forwarding. Do not build against KKS:
a DLL built against Unity 2019 modules does not load in KK.

    python build.py --game-dir "D:\Games\Koikatsu"

or set KOIKATSU_DIR. Output: build/bin/GIN MaterialEditor Shader List.dll and
build/GIN_MaterialEditor_Shader_List.zip (BepInEx/plugins/<dll> only).

BepInEx warns about a plugin built against a newer BepInEx than the installed
one, so release builds reference an older BepInEx 5 core with --bepinex-core
(the 1.0.0 release used BepInEx 5.4.19 with HarmonyX 2.9.0).
"""
import argparse
import hashlib
import os
import subprocess
import sys
import zipfile
from pathlib import Path

NAME = "GIN MaterialEditor Shader List"
ZIP_NAME = "GIN_MaterialEditor_Shader_List.zip"
DEFAULT_COMPILER = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET/Framework/v3.5/csc.exe"


def main():
    root = Path(__file__).resolve().parent
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--game-dir", help="Koikatsu (KK) folder with BepInEx 5 installed (default: KOIKATSU_DIR)")
    parser.add_argument("--bepinex-core", help="folder with the BepInEx.dll and 0Harmony.dll to reference (default: <game-dir>/BepInEx/core)")
    parser.add_argument("--compiler", default=str(DEFAULT_COMPILER), help="C# compiler (.NET Framework 3.5 csc.exe)")
    parser.add_argument("--out", default=str(root / "build"), help="output folder (default: build)")
    args = parser.parse_args()

    game_arg = args.game_dir or os.environ.get("KOIKATSU_DIR")
    if not game_arg:
        raise SystemExit("Give --game-dir or set KOIKATSU_DIR to a Koikatsu (KK) folder with BepInEx 5.")
    game = Path(game_arg)
    managed = None
    for data in ("Koikatu_Data", "CharaStudio_Data", "KoikatsuParty_Data"):
        if (game / data / "Managed" / "UnityEngine.dll").is_file():
            managed = game / data / "Managed"
            break
    if managed is None:
        raise SystemExit("No Koikatu_Data/Managed or CharaStudio_Data/Managed in " + str(game))
    if (managed / "UnityEngine.CoreModule.dll").is_file():
        raise SystemExit("This looks like Koikatsu Sunshine (Unity 2019). Build against KK; the same DLL runs in KKS.")

    core = Path(args.bepinex_core) if args.bepinex_core else game / "BepInEx" / "core"
    references = [core / "BepInEx.dll", core / "0Harmony.dll",
                  managed / "UnityEngine.dll", managed / "UnityEngine.UI.dll"]
    for path in references:
        if not path.is_file():
            raise SystemExit("Missing reference: " + str(path))

    out = Path(args.out)
    (out / "bin").mkdir(parents=True, exist_ok=True)
    dll = out / "bin" / (NAME + ".dll")
    command = [args.compiler, "/nologo", "/utf8output", "/target:library", "/optimize+", "/codepage:65001", "/out:" + str(dll)]
    command += ["/reference:" + str(path) for path in references] + [str(path) for path in sorted((root / "src").glob("*.cs"))]
    result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace")
    log = (result.stdout + result.stderr).strip()
    if log:
        print(log)
    if result.returncode != 0:
        raise SystemExit("BUILD FAILED")

    package = out / ZIP_NAME
    with zipfile.ZipFile(package, "w", zipfile.ZIP_DEFLATED) as archive:
        archive.write(dll, "BepInEx/plugins/" + dll.name)
    for path in (dll, package):
        print(hashlib.sha256(path.read_bytes()).hexdigest().upper(), path)


if __name__ == "__main__":
    sys.exit(main())
