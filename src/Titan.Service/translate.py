"""One private English to Hindi translation. All text travels on stdio."""
import sys
import pathlib
import json
import re

root = pathlib.Path(sys.argv[1])
sys.path.insert(0, str(root / "lib"))
import ctranslate2
import sentencepiece

model_dir = root / "en_hi"
tokenizer = sentencepiece.SentencePieceProcessor(model_file=str(model_dir / "sentencepiece.model"))
engine = ctranslate2.Translator(str(model_dir / "model"), device="cpu", compute_type="int8", intra_threads=4)
source = json.loads(sys.stdin.readline())
sentences = [s.strip() for s in re.split(r"(?<=[.!?])\s+|\n+", source) if s.strip()]
if not sentences or len(sentences)>8 or len(source)>1500:
    raise ValueError("Outside short-answer limits")
tokens = tokenizer.encode(sentences, out_type=str)
results = engine.translate_batch(tokens, beam_size=4, max_decoding_length=180, no_repeat_ngram_size=4)
lines = [tokenizer.decode(r.hypotheses[0]) for r in results]
if all(lines):
    print(" ".join(lines))

