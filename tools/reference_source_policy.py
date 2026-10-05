"""Three exact approved historical bundles may contain immutable source evidence."""
import sys
from pathlib import Path, PurePosixPath

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from workboard import reference_bundle


RELOAD_BUNDLE = "tests/NEngine.Integration.Tests/NativeFitting/ReloadReference/Approved/.bundle"
MIXED_TAIL_BUNDLE = "tests/NEngine.Integration.Tests/NativeFitting/MixedTailReference/Approved/.bundle"
EMPTY_DRONE_BAY_BUNDLE = "tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneBayReference/Approved/.bundle"


def immutable_sources(root, names):
    """Validate publication and every historical member before granting any source exception.

    Approval is an independently reviewed repository artifact, not an authentication signature.
    This gate verifies its exact binding; it never authors approval or checks mutable live inputs.
    """
    immutable = set()
    for relative in (RELOAD_BUNDLE, MIXED_TAIL_BUNDLE, EMPTY_DRONE_BAY_BUNDLE):
        prefix = relative + "/"
        bundle = reference_bundle._path(root, relative)
        recorded = any(name == relative or name.startswith(prefix) for name in names)
        if not bundle.exists() and not recorded:
            continue
        manifest, digest = reference_bundle._manifest(bundle)
        publication = reference_bundle._json(reference_bundle._path(bundle, "publication.json").read_bytes())
        reference_bundle._approval(publication["approval"], digest, relative)
        reference_bundle._name(publication["approval_file"]["path"])
        candidate = PurePosixPath(publication["candidate"])
        target = PurePosixPath(relative)
        if candidate == target or candidate in target.parents or target in candidate.parents:
            raise ValueError("Publication candidate must be separate from the approved target")
        members = {entry["stored"] for entry in manifest["files"]}
        members.update(("manifest.json", "approval.json", "publication.json"))
        immutable.update(prefix + name for name in members)
    return frozenset(immutable)
