# Nihil Force 3D demo film
python3 scenes.py  -> out/*.bin (scripted scenes)
gcc -O3 -march=native -ffast-math -fopenmp draw.c -o draw -lm
python3 make.py "out/Nihil Force 1.0 demo 3D.mp4"  (needs the release Sounds in /tmp/demo/NihilForce/Sounds)
