"""Compiles Math Quest's scripts (the game assembly and the editor assembly) without opening Unity.

It copies Unity's generated project files (MathQuest.Runtime.csproj, MathQuest.Editor.csproj) into temporary ones whose
file list is every script in the folder, so newly added or moved scripts are included even before Unity regenerates
its project files. The temporary files are deleted afterwards.

Needs: the .NET SDK (dotnet), and the project opened in Unity at least once (so its .csproj files exist).
Run from anywhere:  python tools/compile-check/compile_check.py
Exit code 0 when everything compiles.
"""
import os
import re
import shutil
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PROJECT = os.path.join(REPO, "Math Quest")
SCRIPTS = "Assets/Math Quest/Scripts"


def make(source, target, include, exclude=None, replace=None):
    text = open(os.path.join(PROJECT, source), encoding="utf-8").read()
    text = re.sub(r'\s*<Compile Include="[^"]*" />', "", text)
    item = f'<Compile Include="{include}"' + (f' Exclude="{exclude}"' if exclude else "") + " />"
    text = text.replace("</Project>", f"  <ItemGroup>\n    {item}\n  </ItemGroup>\n</Project>")
    for old, new in (replace or {}).items():
        text = text.replace(old, new)
    open(os.path.join(PROJECT, target), "w", encoding="utf-8").write(text)


def main():
    for needed in ("MathQuest.Runtime.csproj", "MathQuest.Editor.csproj"):
        if not os.path.exists(os.path.join(PROJECT, needed)):
            print(f"{needed} is missing: open the project in Unity once so it generates its project files.")
            return 2
    make("MathQuest.Runtime.csproj", "MathQuest.CheckRuntime.csproj", f"{SCRIPTS}/**/*.cs", f"{SCRIPTS}/Editor/**")
    make("MathQuest.Editor.csproj", "MathQuest.CheckEditor.csproj", f"{SCRIPTS}/Editor/**/*.cs",
         replace={"MathQuest.Runtime.csproj": "MathQuest.CheckRuntime.csproj"})
    try:
        result = subprocess.run(["dotnet", "build", "MathQuest.CheckEditor.csproj", "-nologo", "-v", "q"],
                                cwd=PROJECT, capture_output=True, text=True)
        output = result.stdout + result.stderr
        errors = sorted(set(line.strip() for line in output.splitlines() if "error" in line and "CS" in line))
        for line in errors:
            print(line)
        print("Build succeeded." if result.returncode == 0 else f"Build failed ({len(errors)} errors).")
        return result.returncode
    finally:
        for name in ("MathQuest.CheckRuntime.csproj", "MathQuest.CheckEditor.csproj"):
            path = os.path.join(PROJECT, name)
            if os.path.exists(path):
                os.remove(path)
        for folder in ("obj", "Temp"):
            root = os.path.join(PROJECT, folder)
            if os.path.isdir(root):
                for entry in os.listdir(root):
                    if "MathQuest.Check" in entry:
                        shutil.rmtree(os.path.join(root, entry), ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main())
