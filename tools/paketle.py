"""Ekran tasarımlarını (yerelde duran src/FiratERP.Desktop/Screens klasörü) tek pakete toplar: Assets/ekranlar.pak"""
import pathlib, zipfile
kok = pathlib.Path(__file__).resolve().parent.parent / "src" / "FiratERP.Desktop"
kaynak, hedef = kok / "Screens", kok / "Assets" / "ekranlar.pak"
ad = {"body.html": "body", "styles.css": "styles"}
with zipfile.ZipFile(hedef, "w", zipfile.ZIP_DEFLATED) as z:
    n = 0
    for f in sorted(kaynak.rglob("*")):
        if f.is_file():
            yol = f.relative_to(kaynak)
            z.write(f, (yol.parent / ad.get(yol.name, yol.name)).as_posix()); n += 1
print(f"{n} dosya -> {hedef.name} ({hedef.stat().st_size // 1024} KB)")
