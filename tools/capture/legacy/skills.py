"""Case skill profiles for the unchanged frozen CLI's native skill-level dictionary."""


def validate_case(case, path):
    if not isinstance(case.get("eft"), str) or not case["eft"].strip():
        raise ValueError("NO_EFT: case EFT is null or empty")
    if case["id"] != path.stem:
        raise ValueError("CASE_FORMAT: expected filename id")


def expand(profile, published):
    if profile == "all5":
        return published
    levels = [profile["default"], *profile["levels"].values()]
    if any(type(level) is not int or not 0 <= level <= 5 for level in levels):
        raise ValueError("Skill level must be 0..5")
    result = dict.fromkeys(published, profile["default"])
    result.update(profile["levels"])
    return result
