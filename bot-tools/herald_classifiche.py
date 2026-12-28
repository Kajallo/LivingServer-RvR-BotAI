"""Called every 10 minutes by auto-server.ps1: writes the new Herald (herald_build.py)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import herald_build
d, path = herald_build.build(os.path.abspath(sys.argv[1]))
print(path, len(d["people"]), "characters")
