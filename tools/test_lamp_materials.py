"""The emissive materials of the game must really glow.

URP Lit keeps a material's `_EMISSION` keyword only while its global-illumination flags say that it emits
(`BaseShaderGUI.SetMaterialKeywords`). A material with an emission colour and the flags at "None" loses the keyword the next time
Unity saves it, and from then on glows nowhere: this switched off every lamp bulb, shade and ceiling panel of the floors, and the
lift's arrow, without a compile error, a log line or a red test. Found on 2026-12-03 by looking at a photograph.
"""
import re
import unittest
from pathlib import Path

ASSETS = Path(__file__).resolve().parents[1] / "unity" / "PryingEyes" / "Assets" / "_PryingEyes"
URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
# The lamps of the floors. They must be there: a checkout without them would pass the sweep with nothing to look at.
LAMPS = ("Materials/Bulb.mat", "Materials/LampShade.mat", "Materials/SconceBulb.mat", "Materials/CabLamp.mat",
         "Materials/ElevArrow.mat", "Materials/Kit/kit_neon.mat")
# Black in the file and lit by the game while it runs (the lift's arrow): the shader variant must be there all the same.
LIT_AT_RUN_TIME = ("Materials/ElevArrow.mat",)


def read(path):
    text = path.read_text(encoding="utf-8", errors="replace").replace("\r\n", "\n")
    shader = re.search(r"m_Shader: \{[^}]*guid: (\w+)", text)
    keywords = re.search(r"m_ValidKeywords:(.*?)m_InvalidKeywords", text, re.S)
    flags = re.search(r"m_LightmapFlags: (\d+)", text)
    colour = re.search(r"- _EmissionColor: \{r: ([^,]+), g: ([^,]+), b: ([^,]+),", text)
    return {
        "shader": shader.group(1) if shader else "",
        "keyword": bool(keywords) and "- _EMISSION\n" in keywords.group(1),
        "flags": int(flags.group(1)) if flags else 0,
        "emission": max(float(colour.group(i)) for i in (1, 2, 3)) if colour else 0.0,
    }


class EmissiveMaterials(unittest.TestCase):
    def test_the_lamp_materials_are_there_and_readable(self):
        self.assertEqual([], [name for name in LAMPS if not (ASSETS / name).is_file()])
        bulb = read(ASSETS / "Materials/Bulb.mat")
        self.assertEqual(URP_LIT, bulb["shader"])
        self.assertGreater(bulb["emission"], 1.0)

    def test_every_material_with_an_emission_keeps_its_glow(self):
        dull = []
        for path in sorted(ASSETS.rglob("*.mat")):
            material = read(path)
            name = path.relative_to(ASSETS).as_posix()
            if material["shader"] != URP_LIT or (material["emission"] <= 0.001 and name not in LIT_AT_RUN_TIME):
                continue
            if not material["keyword"] or not material["flags"] & 3:
                dull.append(f"{name}: _EMISSION {'on' if material['keyword'] else 'MISSING'}, lightmap flags {material['flags']}")
        self.assertEqual([], dull, "these materials have an emission that will not show: enable _EMISSION and set the lightmap "
                                   "flags to Realtime or Baked emissive (HotelBuilder.Emissive)")


if __name__ == "__main__":
    unittest.main()
