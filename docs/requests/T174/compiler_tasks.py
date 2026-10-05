"""Resolve imported SDK UsingTask declarations before build; reject every unknown task load."""
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET
import compiler_runtime


PROPERTY = r"\$\(([A-Za-z_][A-Za-z_0-9]*)\)"
ROOTED_DLL = r"[A-Za-z]:[\\/][^\r\n]*?\.dll"


def declarations(text):
    return [dict(element.attrib) for element in ET.fromstring(text).iter()
            if element.tag.split("}")[-1] == "UsingTask"]


def property_names(rows):
    return sorted({name for row in rows for value in row.values() for name in re.findall(PROPERTY, value)}
                  | {"MSBuildRuntimeType", "MSBuildToolsVersion"})


def false_conjunct(condition, properties):
    # Only a false standalone equality in a conjunction proves exclusion; unknown conditions are retained.
    if re.search(r"\bor\b", condition, re.I):
        return None
    for part in re.split(r"\s+and\s+", condition, flags=re.I):
        match = re.fullmatch(r"'\$\(([A-Za-z_][A-Za-z_0-9]*)\)'\s*(==|!=)\s*'([^']*)'", part.strip())
        if match:
            name, operator, value = match.groups()
            if name not in properties:
                continue
            equal = properties[name].casefold() == value.casefold()
            if equal != (operator == "=="):
                return {"clause": part, "property": name, "actual_value": properties[name]}
    return None


def resolve(rows, properties, host):
    result = []
    for row in rows:
        false = false_conjunct(row.get("Condition", ""), properties)
        if false:
            result.append({"declaration": row, "excluded_false_conjunct": false})
            continue
        assert not row.get("TaskFactory"), "New task factory requires source review"
        expression = row.get("AssemblyFile") or row.get("AssemblyName")
        assert expression, "UsingTask assembly missing"
        value = re.sub(PROPERTY, lambda m: properties[m[1]], expression)
        assert "$" not in value, "Unresolved UsingTask assembly expression: " + expression
        if "AssemblyName" in row:
            value = value.split(",", 1)[0] + ".dll"
        path = Path(value)
        path = (path if path.is_absolute() else host / path).resolve()
        assert path.is_relative_to(host) and path.is_file(), "SDK task assembly unavailable: " + str(path)
        result.append({"declaration": row, "actual_path": str(path), "queried_expression": expression})
    return result


def members(entries, host, base_paths, read):
    paths = set()
    closures = []
    for entry in sorted(entries):
        if entry.with_suffix(".deps.json").is_file():
            assets, closure = compiler_runtime.declared(entry, read)
        elif entry.parent == host:
            assert entry in base_paths, "Root SDK task missing from complete host manifests"
            assets = {entry}
            closure = {"entry": str(entry), "deps": None, "covered_by": str(host / "MSBuild.deps.json"),
                       "assets": [{"deployment_paths": [str(entry)]}]}
        else:
            # SDK task directory has no dependency manifest: preserve its complete deployed file image.
            assert entry.parent.is_relative_to(host), "Task deployment directory outside SDK"
            assets = {p.resolve() for p in entry.parent.rglob("*") if p.is_file()}
            assert entry in assets
            closure = {"entry": str(entry), "deps": None, "deployment_directory": str(entry.parent),
                       "assets": [{"deployment_paths": [str(p)]} for p in sorted(assets)]}
        paths.update(assets)
        closures.append(closure)
    return paths, closures


def prepare(sdk, host, projects, generated, command, read, base_paths, save):
    paths = {host / "Microsoft.Common.tasks", host / "Microsoft.Common.overridetasks"}
    defaults = [row for p in sorted(paths) for row in declarations(p.read_text(encoding="utf-8-sig"))]
    evaluations = []
    entries = set()
    for index, project in enumerate(projects):
        preprocessed = generated / ("tasks-preprocess-" + str(index) + ".xml")
        pp_argv, _ = command(sdk, project, "-preprocess:" + str(preprocessed))
        text = preprocessed.read_text(encoding="utf-8-sig")
        imports = re.findall(r"^\s*([A-Za-z]:[^\r\n<>]*\.(?:props|targets|csproj))\s*$", text, re.M)
        paths.update(Path(p).resolve() for p in imports)
        rows = declarations(text) + defaults
        names = property_names(rows)
        argv, output = command(sdk, project, "-getProperty:" + ",".join(names))
        properties = json.loads(output[output.index("{"):])["Properties"]
        assert properties["MSBuildRuntimeType"] == "Core" and properties["MSBuildToolsVersion"] == "Current"
        resolved = resolve(rows, properties, host)
        entries.update(Path(row["actual_path"]) for row in resolved if "actual_path" in row)
        evaluations.append({"project": project, "preprocess_argv": pp_argv, "property_argv": argv,
                            "properties": properties, "using_tasks": resolved})
    assets, closures = members(entries, host, base_paths, read)
    paths.update(assets)
    proof = {"projects": evaluations, "declared_task_closures": closures, "acceptance_evidence": False}
    save(generated / "task-declarations-before.json", proof)
    return paths, proof


def observed(log, retained, assembly_names):
    lines = [line for line in log.splitlines() if "TaskRun" in line]
    observed = []
    for line in lines:
        paths = {str(Path(p).resolve()) for p in re.findall(ROOTED_DLL, line)}
        assert paths, "TaskRun line has no supported rooted DLL location"
        assert paths <= retained, "Unretained native task dependency/resource"
        observed.append({"native_line": line, "actual_paths": sorted(paths)})
    assert observed, "Native TaskRun load records missing"
    loader_lines = [line for line in log.splitlines() if re.search(
        r"正在使用程序集|Using .* task from assembly", line)]
    named = []
    for line in loader_lines:
        paths = {str(Path(p).resolve()) for p in re.findall(ROOTED_DLL, line)}
        if paths:
            assert paths <= retained, "Unretained native task assembly loader"
        else:
            names = re.findall(r'(?:程序集[“"]|assembly ")([^"”]+)', line)
            assert names and set(names) <= assembly_names, "Unknown native assembly-name task loader"
            named.append({"native_line": line, "assembly_names": names, "physical_path_observed": False})
    return {"actual_task_runtime_loads": observed, "actual_task_loader_lines": loader_lines,
            "actual_task_name_only_loaders": named}
