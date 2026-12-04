import hashlib
import os
from pathlib import Path
from tempfile import TemporaryDirectory
from time import monotonic
from urllib.request import urlopen

ZOO = "https://media.githubusercontent.com/media/opencv/opencv_zoo/main/models/"
FAS = "https://github.com/serengil/deepface_models/releases/download/v1.0/"
ARTIFACTS = (
    ("face_recognition_sface_2021dec.onnx", ZOO + "face_recognition_sface/",
     38696353, "0ba9fbfa01b5270c96627c4ef784da859931e02f04419c829e83484087c34e79"),
    ("face_detection_yunet_2023mar.onnx", ZOO + "face_detection_yunet/",
     232589, "8f2383e4dd3cfbb4553ea8718107fc0423210dc964f9f4280604804ed2552fa4"),
    ("2.7_80x80_MiniFASNetV2.onnx", FAS,
     1746407, "2e0b0bdcdaf2ed0e8ceae7a8588a8b029c0f1bf2b15876eee942b68ce51bbb29"),
    ("4_0_0_80x80_MiniFASNetV1SE.onnx", FAS,
     1745918, "1e2645be6e42759714f19ee23641366cf3d86cba5f169964880894a1fc188275"),
)


def weights_dir():
    return Path(os.environ.get("DEEPFACE_HOME", Path.home())) / ".deepface" / "weights"


def ready(check_hash=False):
    directory = weights_dir()
    return all(valid(directory / name, size, digest, check_hash) for name, _, size, digest in ARTIFACTS)


def valid(path, size, digest, check_hash=True):
    if not path.is_file() or path.stat().st_size != size:
        return False
    if not check_hash:
        return True
    with path.open("rb") as content:
        return hashlib.file_digest(content, "sha256").hexdigest() == digest


def prepare():
    directory = weights_dir()
    directory.mkdir(parents=True, exist_ok=True)
    for name, base, size, digest in ARTIFACTS:
        target = directory / name
        if valid(target, size, digest):
            continue
        print("Descargando pesos:", name, flush=True)
        deadline = monotonic() + 600
        with TemporaryDirectory(dir=directory) as scratch:
            temporary = Path(scratch) / name
            with urlopen(base + name, timeout=30) as response, temporary.open("wb") as output:
                remaining = size
                while chunk := response.read(256 * 1024):
                    remaining -= len(chunk)
                    if remaining < 0 or monotonic() > deadline:
                        raise RuntimeError(f"Descarga de pesos fuera de límite: {name}")
                    output.write(chunk)
            if not valid(temporary, size, digest):
                raise RuntimeError(f"SHA-256 incorrecto para {name}")
            temporary.replace(target)


if __name__ == "__main__":
    prepare()
