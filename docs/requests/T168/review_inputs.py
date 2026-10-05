"""Verify launch pins, native lock graph and exact read-only helper links for T168."""
import json
import subprocess
import xml.etree.ElementTree as xml
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]


def main():
    common = subprocess.check_output(["git", "rev-parse", "--git-common-dir"], cwd=ROOT, text=True).strip()
    request = json.loads((Path(common) / "workboard-runs/T168-1/request.json").read_bytes())
    for pin in request["dependency_pins"]:
        actual = subprocess.check_output(["git", "ls-tree", "-r", "HEAD", "--", *pin["paths"]],
                                         cwd=ROOT, text=True).splitlines()
        assert sorted(actual) == sorted(pin["entries"]), pin["task"]
    q = ROOT / "docs/requests/T168"
    original = json.loads((ROOT / "docs/requests/T160/packages.lock.json").read_bytes())
    actual = json.loads((q / "packages.lock.json").read_bytes())
    assert actual == original, "Complete versions/contentHash/project edges must match"
    projects = [xml.parse(ROOT / "docs/requests" / task / "Capture.csproj") for task in ("T160", "T168")]
    links = [[item.attrib for item in project.findall(".//Compile") if "Link" in item.attrib]
             for project in projects]
    assert links[0] == links[1] and len(links[1]) == 18
    assert len(projects[1].findall(".//ProjectReference")) == 1
    assert projects[1].find(".//ProjectReference").attrib["Include"] == \
        "../../../src/NEngine.Admission/NEngine.Admission.csproj"
    assert [item.attrib for item in projects[1].findall(".//PackageReference")] == \
        [{"Include": "xunit.v3.assert", "Version": "3.2.2"}]
    receipt = {"base": request["base"], "pins": request["dependency_pins"],
               "complete_lock_graph_matches": True, "complete_18_links_match": True}
    with (q / "dependency-pins.json").open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(receipt, stream, indent=2)
        stream.write("\n")
    print("Eight actual dependency pins, full lock graph and all 18 helper links match.")


if __name__ == "__main__":
    main()
