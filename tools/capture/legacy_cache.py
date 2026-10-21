"""Bind reused native outputs to their exact fitting and metrics inputs."""
from pathlib import Path


def validate_inputs(previous, current, eft, command, options, read):
    if (previous / "source.eft").read_text(encoding="utf-8") != eft:
        raise ValueError("CACHE_INPUT: EFT differs from the previous capture")
    if command in ("sde-fit", "sde-warp-time"):
        if read(previous / "fit-all5.json") != read(current / "fit-all5.json"):
            raise ValueError("CACHE_INPUT: native fit differs from the previous capture")
    if command == "sde-fit":
        metrics = Path(options[options.index("--metrics") + 1])
        if read(previous / metrics.name) != read(metrics):
            raise ValueError("CACHE_INPUT: metrics context differs from the previous capture")
