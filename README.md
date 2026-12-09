# ARtest — Réalité augmentée et langue des signes (LSF)

> Application de réalité augmentée Unity (AR Foundation / ARCore) pour afficher une main 3D (modélisée sous Blender) et des signes, avec capture de poses (scripts `SignHand`, `SignLibrary`, `SignMenu`, `PoseCapture`). Description déduite des noms de fichiers — à ajuster.

## Technologies

- Unity 6000.3.10f1
- AR Foundation + ARCore XR Plugin
- Blender (dossier `BlenderHand`, script `build_hand.py`)
- C#

## Installation

1. Installer Unity Hub + l'éditeur **6000.3.10f1** avec le module **Android Build Support**.
2. *Add project from disk* → sélectionner ce dossier.
3. Un téléphone Android compatible ARCore est nécessaire pour tester en conditions réelles.

## Lancement

Build Settings → Android → *Build And Run* avec le téléphone connecté en mode développeur.

## Notes

- Les APK ne sont pas dans le dépôt : à publier dans l'onglet *Releases*.

## Auteur

**Omar Kochtane** — ISET Kélibia
