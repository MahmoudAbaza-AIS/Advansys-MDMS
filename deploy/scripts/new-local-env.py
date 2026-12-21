"""Create deploy/.env with random local passwords from deploy/.env.example.

Refuses to overwrite an existing deploy/.env. Standard library only.
Usage: python -I deploy/scripts/new-local-env.py
"""
from __future__ import annotations

import secrets
import sys
from pathlib import Path

DEPLOY = Path(__file__).resolve().parent.parent


def main() -> int:
    target = DEPLOY / ".env"
    if target.exists():
        print(f"{target} already exists; not overwritten.")
        return 0
    lines = []
    for line in (DEPLOY / ".env.example").read_text(encoding="utf-8").splitlines():
        if "=CHANGE_ME" in line:
            key = line.split("=", 1)[0]
            # The suffix guarantees upper case, lower case and a digit (administrator password policy).
            line = f"{key}={secrets.token_urlsafe(24)}Aa1"
        lines.append(line)
    target.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"Wrote {target} with random local passwords.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
