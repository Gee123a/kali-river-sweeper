# Texturing

Tekstur KALI tidak dilukis manual di Blender: semuanya dibuat oleh skrip, lalu langsung ditulis ke folder Unity.
KALI textures are not hand-painted in Blender: scripts generate them straight into the Unity folders.

| Tekstur / Texture | Dibuat oleh / Made by | Hasil / Output |
|---|---|---|
| Lingkungan (tanah, talud, lumpur, kayu, seng, dinding) | `blender/Scripts/wesley_env/textures.py` (`build_env.py -- textures`) | `unity/Assets/_Project/Environment/Textures/` |
| Atlas alat / Tools atlas | `blender/Scripts/kali_blender/tools_common.py` | `unity/Assets/_Project/Props/Tools/Textures/` |
| Atlas sampah / Trash atlas | `blender/Scripts/kali_blender/trash_common.py` | `unity/Assets/_Project/Props/Trash/Textures/` |
| Atlas bundel / Bundles atlas | `blender/Scripts/kali_blender/bundles_common.py` | `unity/Assets/_Project/Props/Bundles/Textures/` |
| Atlas produk / Products atlas | `blender/Scripts/kali_blender/products_common.py` | `unity/Assets/_Project/Props/Products/Textures/` |
| Atlas peralatan (+ Emission) | `blender/Scripts/kali_blender/equipment_common.py` | `unity/Assets/_Project/Props/Equipment/Textures/` |
| Palet warga & lengan / Villager + arms palettes | `blender/Scripts/kali_blender/rigging_common.py` | `unity/Assets/_Project/Rigging/Textures/` |

`Previews/` menyimpan gambar cek hasil skrip (bukan aset game), misalnya `preview_terrain_map.png`
(peta atas terrain dengan 53 node `kali-river-map.json`).
