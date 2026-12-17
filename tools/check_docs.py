#!/usr/bin/env python3
"""Check local Markdown links and fenced code blocks."""

import re
import subprocess
import sys
from pathlib import Path
from pathlib import PurePosixPath
from typing import Optional
from urllib.parse import unquote, urlsplit


ROOT = Path(__file__).resolve().parent.parent
FENCE = re.compile(r"^ {0,3}(`{3,}|~{3,})")
LINK = re.compile(r"!?\[[^\]]*\]\((<[^>]+>|[^)\s]+)(?:\s+['\"][^'\"]*['\"])?\)")


def check_markdown(
    path: Path,
    root: Path,
    repository_files: Optional[set[Path]] = None,
) -> list[str]:
    root = root.resolve()
    path = path.resolve()
    if repository_files is None:
        repository_files = {
            entry.relative_to(root)
            for entry in root.rglob("*")
            if entry.is_file()
        }
    errors = []
    fence = None
    try:
        lines = path.read_text(encoding="utf-8").splitlines()
    except (OSError, UnicodeError) as exc:
        return [f"{path}: cannot read UTF-8: {exc}"]

    for number, line in enumerate(lines, 1):
        match = FENCE.match(line)
        if match:
            marker = match.group(1)
            if fence is None:
                fence = (marker[0], len(marker), number)
            elif (
                marker[0] == fence[0]
                and len(marker) >= fence[1]
                and not line[match.end():].strip()
            ):
                fence = None
            continue
        if fence is not None:
            continue
        searchable_line = _without_inline_code(line)
        for match in LINK.finditer(searchable_line):
            target = match.group(1).strip("<>")
            try:
                url = urlsplit(target)
            except ValueError as exc:
                errors.append(f"{path}:{number}: invalid link target: {target}: {exc}")
                continue
            if url.scheme or url.netloc or not url.path:
                continue
            relative = unquote(url.path)
            try:
                source_parts = path.parent.relative_to(root).parts
            except ValueError:
                errors.append(f"{path}:{number}: source file is outside repository")
                continue
            parts = [] if relative.startswith("/") else list(source_parts)
            escaped = False
            for part in PurePosixPath(relative.replace("\\", "/")).parts:
                if part in ("", "/", "."):
                    continue
                if part == "..":
                    if not parts:
                        escaped = True
                        break
                    parts.pop()
                else:
                    parts.append(part)
            if escaped:
                errors.append(f"{path}:{number}: link target escapes repository: {target}")
                continue
            destination = root.joinpath(*parts)
            try:
                resolved = destination.resolve(strict=False)
                repo_relative = resolved.relative_to(root)
            except (OSError, ValueError):
                errors.append(f"{path}:{number}: link target escapes repository: {target}")
                continue
            if not destination.exists() or not _is_repository_target(
                repo_relative,
                repository_files,
            ):
                errors.append(f"{path}:{number}: missing repository link target: {target}")

    if fence is not None:
        errors.append(f"{path}:{fence[2]}: unclosed code fence")
    return errors


def _without_inline_code(line: str) -> str:
    """Mask complete inline code spans while preserving the original character offsets."""
    masked = list(line)
    index = 0
    while index < len(line):
        if line[index] != "`":
            index += 1
            continue

        slash_count = 0
        preceding = index - 1
        while preceding >= 0 and line[preceding] == "\\":
            slash_count += 1
            preceding -= 1
        run_end = index + 1
        while run_end < len(line) and line[run_end] == "`":
            run_end += 1
        if slash_count % 2:
            index = run_end
            continue

        run_length = run_end - index
        closing_start = run_end
        closing_end = None
        while closing_start < len(line):
            if line[closing_start] != "`":
                closing_start += 1
                continue
            candidate_end = closing_start + 1
            while candidate_end < len(line) and line[candidate_end] == "`":
                candidate_end += 1
            if candidate_end - closing_start == run_length:
                closing_end = candidate_end
                break
            closing_start = candidate_end

        if closing_end is None:
            index = run_end
            continue
        for position in range(index, closing_end):
            masked[position] = " "
        index = closing_end
    return "".join(masked)


def _is_repository_target(relative_path: Path, repository_files: set[Path]) -> bool:
    """Accept targets present in the checkout, not arbitrary host filesystem paths."""
    if relative_path == Path("."):
        return bool(repository_files)
    if relative_path in repository_files:
        return True
    prefix = relative_path.as_posix().rstrip("/") + "/"
    return any(file.as_posix().startswith(prefix) for file in repository_files)


def _repository_files(root: Path) -> set[Path]:
    result = subprocess.run(
        [
            "git",
            "ls-files",
            "--cached",
            "--others",
            "--exclude-standard",
            "-z",
        ],
        cwd=root,
        check=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    return {
        Path(name.decode("utf-8"))
        for name in result.stdout.split(b"\0")
        if name
    }


def main() -> int:
    try:
        repository_files = _repository_files(ROOT)
    except (OSError, subprocess.CalledProcessError) as exc:
        print(f"Cannot list repository files with Git: {exc}", file=sys.stderr)
        return 1

    files = sorted(path for path in repository_files if path.suffix.lower() == ".md")
    if not files:
        print("No Markdown files found.", file=sys.stderr)
        return 1
    errors = []
    for file in files:
        errors.extend(check_markdown(ROOT / file, ROOT, repository_files))
    if errors:
        print("\n".join(errors), file=sys.stderr)
        return 1
    print(f"Markdown links and code fences: {len(files)} files passed.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
