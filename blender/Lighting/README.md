# Lighting

Lighting KALI diatur di Unity, bukan di Blender. Folder ini hanya peta ke tempat yang benar.
KALI lighting lives in Unity, not Blender. This folder only points to the right places.

| Bagian / Part | Lokasi / Where |
|---|---|
| Mesh lampu props (lampion warung, beacon + rotor Pintu Air) | `blender/Modelling/Props/SM_Equipment_Pack.blend`, skrip `blender/Scripts/kali_blender/equipment/equip_01..03` |
| Lampu jalan kampung | `blender/Modelling/Environment/SM_Env_Pack.blend`, skrip `blender/Scripts/wesley_env/lampu.py` (letak: `dressing.py`) |
| Rig lighting scene (`PF_LightingRig`, siang/malam, badai) | `unity/Assets/_Project/Lighting/` (JC) |
| Bayangan / URP pipeline | `unity/Assets/_Project/Lighting/`, `URP_KaliPipeline.asset` (Niki) |

Kalau nanti ada `.blend` khusus lighting (misalnya lookdev), simpan di folder ini.
If a lighting-only `.blend` is ever made (lookdev), keep it here.
