"""Pinned-source checks and native fit dispatch shared by structure source audits."""
import hashlib
import json
import subprocess
import sys
import zipfile

from pyfa_source_audit import verify
from warp_disrupt_actions import COMMIT, ROOT, collector, read


def load_sde(sde, names):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        tables = [{r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
                  for name in names]
    return lock, tables


def legacy_sources(legacy_root, handler_file, recognized, absent):
    def source(path):
        return subprocess.check_output(["git", "-C", str(legacy_root), "show",
                                        f"{COMMIT}:src/NEngine.Core/Dogma/{path}"])

    fitting, handler = source("EveFitting.cs"), source(handler_file)
    assert b'ship.CategoryId != 6' in fitting and b'"EVE_SHIP_CATEGORY"' in fitting
    assert b'module.CategoryId != 7' in fitting and b'"EVE_MODULE_CATEGORY"' in fitting
    assert recognized in handler
    matches = subprocess.run(["git", "-C", str(legacy_root), "grep", "-n", "-E",
                              absent, COMMIT, "--", "src"], capture_output=True)
    assert matches.returncode == 1
    return {"EveFitting.cs": hashlib.sha256(fitting).hexdigest(),
            handler_file: hashlib.sha256(handler).hexdigest()}


class NativeStructureAudit:
    """Bootstrap pinned Pyfa once, then trace legal online/active Fortizar fits."""

    def __init__(self, args, effect_id, effect_name, fit_name, skills):
        verify(args.pyfa)
        self.pyfa = collector("pyfa")
        self.pyfa.DB = args.db
        self.pyfa.bootstrap(args.pyfa, False, args.sde)
        import eos.effects
        from eos.saveddata.character import Character

        self.effect = getattr(eos.effects, f"Effect{effect_id}")
        self.effect_name = effect_name
        self.fit_name = fit_name
        # Initialize profiles before transient native fits enter the ORM session.
        profiles = {"all0": Character.getAll0, "all5": Character.getAll5}
        self.characters = {s: profiles[s]() for s in skills}

    def control(self, tid, script, state, skills, *, rig=None, security=None):
        import eos.db
        from eos.const import FittingModuleState, FitSystemSecurity
        from eos.saveddata.citadel import Citadel
        from eos.saveddata.fit import Fit
        from eos.saveddata.module import Module

        fit = Fit(Citadel(eos.db.getItem(35833)), self.fit_name)  # Fortizar
        if security is not None:
            fit.systemSecurity = getattr(FitSystemSecurity, security)
        fit.character = self.characters[skills]
        module = Module(eos.db.getItem(tid))
        module.state = {"online": FittingModuleState.ONLINE, "active": FittingModuleState.ACTIVE}[state]
        if script is not None:
            charge = eos.db.getItem(script)
            assert module.isValidCharge(charge)
            module.charge = charge
        assert not fit.ignoreRestrictions and module.fits(fit) and module.isValidState(module.state)
        fit.modules.append(module)
        module.owner = fit  # Native service/port/eft.py binds ownership after appending.
        if rig is not None:
            fitted_rig = Module(eos.db.getItem(rig))
            assert fitted_rig.fits(fit)
            fit.modules.append(fitted_rig)
            fitted_rig.owner = fit
        assert module in fit.modules and module.owner is fit
        assert module.item.effects[self.effect_name].handler is self.effect.handler
        calls = []

        def profile(frame, event, arg):
            if event == "call" and frame.f_code is self.effect.handler.__code__:
                calls.append(list(frame.f_locals["context"]))

        previous_profile = sys.getprofile()
        try:
            sys.setprofile(profile)
            fit.calculateModifiedAttributes()
        finally:
            sys.setprofile(previous_profile)
        assert calls == ([["module"]] if state == "active" else [])
        assert not module.projected and module.fits(fit)
        return fit, module, calls

    def attributes(self, item):
        ids = {a.name: a.ID for a in item.item.attributes.values()}
        return self.pyfa.export_attrs(item.itemModifiedAttributes, ids)
