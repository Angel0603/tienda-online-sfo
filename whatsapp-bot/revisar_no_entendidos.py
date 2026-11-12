"""Resumen de lo que el bot no entendió. Uso:  python revisar_no_entendidos.py"""
import json
import os
from collections import Counter
from services.texto import PALABRAS_VACIAS

RUTA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "logs", "no_entendidos.jsonl")

if not os.path.exists(RUTA):
    print("Todavía no hay mensajes registrados.")
    raise SystemExit

registros = [json.loads(l) for l in open(RUTA, encoding="utf-8") if l.strip()]
print(f"Total de mensajes no entendidos: {len(registros)}\n")

print("Por motivo:")
for motivo, n in Counter(r["motivo"] for r in registros).most_common():
    print(f"  {n:4}  {motivo}")

print("\nMensajes más repetidos:")
for texto, n in Counter(r["normalizado"] for r in registros if r["normalizado"]).most_common(25):
    print(f"  {n:4}  {texto}")

print("\nPalabras más frecuentes (candidatas para agregar al bot):")
palabras = Counter(w for r in registros for w in r["normalizado"].split()
                   if len(w) > 2 and w not in PALABRAS_VACIAS)
for palabra, n in palabras.most_common(30):
    print(f"  {n:4}  {palabra}")
