"""Verify sample output and malformed inputs with an already built project."""
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
COMMAND = ["dotnet", str(ROOT / "bin/Release/net8.0/App.dll")]


def run(path, expected_code=0):
    result = subprocess.run([*COMMAND, str(path)], cwd=ROOT, text=True, capture_output=True, timeout=20)
    assert result.returncode == expected_code, (result.returncode, result.stdout, result.stderr)
    return json.loads(result.stdout) if expected_code == 0 else result.stderr.strip()


def variant(data, expected_code=0):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "input.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return run(path, expected_code)


sample = json.loads((ROOT / "sample.json").read_text(encoding="utf-8"))
report = run(ROOT / "sample.json")
assert variant({}, 2), "Expected a clear error for missing input fields"

assert (report["actCount"], report["sceneCount"], report["conflictCount"]) == (2, 4, 1)
assert [row["scene"] for row in report["callSheet"][0]["scenes"]] == ["Discovery", "Transition", "Finale"]
assert report["conflicts"][0] == {
    "act": 1, "prop": "L-01", "firstScene": "Discovery", "firstLocation": "Stage left",
    "secondScene": "Transition", "secondLocation": "Fly rail", "startMinute": 10, "endMinute": 12,
}
assert report["callSheet"][0]["scenes"][0]["calls"][0]["reset"] == "Set hands to noon."
transition = {**sample["scenes"][2], "startMinute": 12}
touching = {**sample, "scenes": [sample["scenes"][0], sample["scenes"][1], transition, sample["scenes"][3]]}
assert variant(touching)["conflictCount"] == 0
same_location = {**sample["scenes"][2], "calls": [{**sample["scenes"][2]["calls"][0], "location": "Stage left"}]}
assert variant({**sample, "scenes": [sample["scenes"][1], same_location]})["conflictCount"] == 0
assert "Unknown prop ID" in variant({**sample, "props": []}, 2)
assert "is repeated" in variant({**sample, "scenes": [sample["scenes"][1]] * 2}, 2)
print("Sample, edge case and invalid input checks passed.")
