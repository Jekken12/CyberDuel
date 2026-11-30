from io import BytesIO
from multiprocessing import get_context
from threading import Lock
from time import monotonic

from .face_weights import ready

MODEL = "SFace-YuNet-ONNX-v1"
SIZE = 128
MAX_IMAGE_BYTES = 1_500_000
PROCESSING_SECONDS = 40
DISTANCE_THRESHOLD = 0.593


class InvalidCapture(ValueError):
    pass


class EngineUnavailable(RuntimeError):
    pass


class EngineBusy(RuntimeError):
    pass


def warmup():
    if not ready(check_hash=True):
        raise EngineUnavailable("Ejecuta python -m app.face_weights para preparar los pesos oficiales.")
    import cv2
    from deepface import DeepFace

    cv2.setNumThreads(1)
    for task, model in (("facial_recognition", "SFace"), ("face_detector", "yunet"),
                        ("spoofing", "Fasnet")):
        DeepFace.build_model(model, task=task)
    return DeepFace


def extract(data, media_type, make_photo=False, *, anti_spoofing=True):
    import cv2
    import numpy as np
    from PIL import Image, ImageOps
    from deepface import DeepFace
    from deepface.modules.exceptions import FaceNotDetected

    try:
        with Image.open(BytesIO(data), formats=["JPEG", "PNG"]) as image:
            if Image.MIME.get(image.format) != media_type or getattr(image, "n_frames", 1) != 1:
                raise InvalidCapture("Usa una imagen JPEG o PNG de un solo fotograma.")
            if not all(160 <= n <= 1920 for n in image.size) or image.width * image.height > 2_100_000:
                raise InvalidCapture("La resolución de la captura está fuera del intervalo admitido.")
            rgb = ImageOps.exif_transpose(image).convert("RGB")
            frame = cv2.cvtColor(np.asarray(rgb), cv2.COLOR_RGB2BGR)
    except (OSError, SyntaxError, Image.DecompressionBombError):
        raise InvalidCapture("La imagen está dañada o tiene un formato no admitido.") from None

    try:
        faces = DeepFace.extract_faces(frame, detector_backend="yunet", align=True,
                                       anti_spoofing=False,
                                       color_face="bgr", normalize_face=False)
    except FaceNotDetected:
        raise InvalidCapture("No se detectó un rostro. Colócate frente a la cámara con buena luz.") from None
    if len(faces) != 1:
        raise InvalidCapture("La captura debe contener un solo rostro.")
    region = faces[0]["facial_area"]
    x, y, w, h = (region[k] for k in ("x", "y", "w", "h"))
    if min(w, h) < 80:
        raise InvalidCapture("Acércate a la cámara y centra el rostro en el marco.")
    if anti_spoofing:
        detector = DeepFace.build_model("Fasnet", task="spoofing")
        is_real, _ = detector.analyze(img=frame, facial_area=(x, y, w, h))
        if not is_real:
            raise InvalidCapture("No se pudo confirmar la presencia de un rostro real en la captura.")
    aligned = faces[0]["face"]
    embedding = DeepFace.represent(aligned, model_name="SFace", detector_backend="skip")[0]["embedding"]
    if len(embedding) != SIZE or not np.isfinite(embedding).all() or not np.linalg.norm(embedding):
        raise EngineUnavailable()
    photo = b""
    if make_photo:
        # Keep room around the detected face. The original crop is independent of the embedding.
        height, width = frame.shape[:2]
        crop_w = min(width, round(height * 120 / 145), round(max(w * 1.45, h * 1.35 * 120 / 145)))
        crop_h = round(crop_w * 145 / 120)
        left = max(0, min(width - crop_w, x + (w - crop_w) // 2))
        top = max(0, min(height - crop_h, y + (h - crop_h) // 2))
        portrait = rgb.crop((left, top, left + crop_w, min(height, top + crop_h)))
        portrait.thumbnail((384, 384), Image.Resampling.LANCZOS)
        with BytesIO() as output:
            portrait.save(output, format="JPEG", quality=88)
            photo = output.getvalue()
    return embedding, photo


def worker(pipe):
    try:
        warmup()
        pipe.send("ready")
        while True:
            data, media_type, make_photo = pipe.recv()
            try:
                pipe.send(("ok", extract(data, media_type, make_photo)))
            except InvalidCapture as error:
                pipe.send(("capture", str(error)))
            finally:
                del data
    except Exception:
        # Model or IPC failures are reported without logging model inputs or exception payloads.
        pass
    finally:
        pipe.close()


class FaceEngine:
    def __init__(self):
        self.lock = Lock()
        self.process = None
        self.pipe = None

    def stop(self):
        if self.pipe is not None:
            self.pipe.close()
            self.pipe = None
        if self.process is not None:
            if self.process.is_alive():
                self.process.kill()
            self.process.join()
            self.process.close()
            self.process = None

    def close(self):
        with self.lock:
            self.stop()

    def run(self, data, media_type, make_photo):
        if not self.lock.acquire(blocking=False):
            raise EngineBusy()
        deadline = monotonic() + PROCESSING_SECONDS
        try:
            if self.process is None or not self.process.is_alive():
                self.stop()
                context = get_context("spawn")
                parent, child = context.Pipe()
                try:
                    process = context.Process(target=worker, args=(child,), daemon=True)
                    process.start()
                    self.pipe, self.process = parent, process
                except OSError:
                    parent.close()
                    raise
                finally:
                    child.close()
                # The process signals readiness before we send a potentially large image.
                if not self.pipe.poll(max(0, deadline - monotonic())) or self.pipe.recv() != "ready":
                    raise EngineUnavailable()
            self.pipe.send((data, media_type, make_photo))
            if not self.pipe.poll(max(0, deadline - monotonic())):
                raise EngineUnavailable()
            result, value = self.pipe.recv()
            if result == "capture":
                raise InvalidCapture(value)
            return value
        except (OSError, EOFError, EngineUnavailable):
            self.stop()
            raise EngineUnavailable() from None
        finally:
            self.lock.release()


if __name__ == "__main__":
    warmup()
