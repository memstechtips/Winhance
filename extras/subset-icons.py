"""Build the checked-in Winhance icon font with fontTools.

Pass SeagullFluentIcons.otf from FluentIcons.WinUI 2.2.339.1
(contentTransitive/FluentIcons.WinUI/Assets). Only needed for icon changes.
"""
import argparse
import hashlib
import re
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont

UI = Path(__file__).resolve().parents[1] / "src/Winhance.UI"
SOURCE_HASH = "d014dc41fdc83ec0ff32dd830c3127bb9d540add5ab2af638f863aa541292212"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("font", type=Path)
    args = parser.parse_args()
    if hashlib.sha256(args.font.read_bytes()).hexdigest() != SOURCE_HASH:
        parser.error("Expected SeagullFluentIcons.otf from FluentIcons.WinUI 2.2.339.1")

    font = TTFont(args.font, recalcTimestamp=False)
    icons = re.findall(r"^\s+(\w+) = (\d+),", (UI / "Glyphs/Icon.cs").read_text(), re.M)
    if not icons or len({n for _, n in icons}) != len(icons):
        parser.error("Missing or duplicate icon IDs")
    keep = set()
    for table in font["cmap"].tables:
        if table.format != 12:
            continue
        for name, number in icons:
            regular = 0xF0000 + 4 * int(number)
            if regular not in table.cmap:
                parser.error(f"{name} has no regular glyph")
            for direction in (0, 0x10000):
                for variant in range(3):
                    cp = regular + direction + variant
                    # Some icons have no color artwork or distinct RTL drawing.
                    table.cmap.setdefault(cp, table.cmap.get(regular + variant, table.cmap[regular]))
                    keep.add(cp)

    job = subset.Subsetter()
    job.populate(unicodes=keep)
    job.subset(font)
    cff = font["CFF "].cff
    cff.fontNames[0] = "WinhanceIcons"
    cff.topDictIndex[0].FamilyName = "Winhance Icons"
    cff.topDictIndex[0].FullName = "Winhance Icons"
    for record in font["name"].names:
        if record.nameID in (1, 3, 4, 6):
            record.string = ("WinhanceIcons" if record.nameID == 6 else "Winhance Icons").encode(record.getEncoding())
    output = UI / "Assets/WinhanceIcons.otf"
    font.save(output)
    if not keep.issubset(TTFont(output).getBestCmap()):
        raise ValueError("Incomplete output character map")
    print(f"{len(icons)} icons, {output.stat().st_size} bytes")


if __name__ == "__main__":
    main()
