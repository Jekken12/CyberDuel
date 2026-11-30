import os
import unittest
from io import BytesIO
from pathlib import Path

from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from fastapi import HTTPException

from app.auth import Player
from app.biometrics import decrypt, distance, encrypt
from app.face_engine import DISTANCE_THRESHOLD, InvalidCapture, extract, warmup


class EncryptionTests(unittest.TestCase):
    def test_unique_nonces_and_binding_to_account_and_purpose(self):
        cipher = AESGCM(AESGCM.generate_key(bit_length=256))
        player = Player("issuer", "owner", "")
        other = Player("issuer", "other", "")
        data = b"fixture"
        ciphertext = encrypt(cipher, player, "photo", data)
        self.assertNotEqual(ciphertext[:12], encrypt(cipher, player, "photo", data)[:12])
        self.assertEqual(decrypt(cipher, player, "photo", ciphertext), data)
        with self.assertRaises(HTTPException):
            decrypt(cipher, other, "photo", ciphertext)
        with self.assertRaises(HTTPException):
            decrypt(cipher, player, "embedding", ciphertext)


@unittest.skipUnless(os.environ.get("CYBERDUEL_FACE_FIXTURES"), "Requiere imágenes locales autorizadas.")
class FaceModelTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.folder = Path(os.environ["CYBERDUEL_FACE_FIXTURES"])
        warmup()

    def get(self, name):
        return (self.folder / f"{name}.jpg").read_bytes()

    def test_distinguishes_two_real_model_comparisons(self):
        # These input files exercise the recognizer independently of presentation-attack detection.
        first, _ = extract(self.get("first"), "image/jpeg", anti_spoofing=False)
        same, _ = extract(self.get("same"), "image/jpeg", anti_spoofing=False)
        other, _ = extract(self.get("other"), "image/jpeg", anti_spoofing=False)
        self.assertLessEqual(distance(first, same), DISTANCE_THRESHOLD)
        self.assertGreater(distance(first, other), DISTANCE_THRESHOLD)

    def test_rejects_empty_and_multiple_faces(self):
        from PIL import Image

        with BytesIO() as blank:
            Image.new("RGB", (400, 400)).save(blank, format="JPEG")
            with self.assertRaisesRegex(InvalidCapture, "No se detectó un rostro"):
                extract(blank.getvalue(), "image/jpeg")
        with self.assertRaisesRegex(InvalidCapture, "un solo rostro"):
            extract(self.get("multiple"), "image/jpeg")

    def test_runs_antispoofing_on_a_single_frame(self):
        # A static fixture may be accepted or rejected by the real model.
        try:
            _, photo = extract(self.get("first"), "image/jpeg", make_photo=True)
        except InvalidCapture as error:
            self.assertIn("presencia de un rostro real", str(error))
        else:
            self.assertTrue(photo.startswith(b"\xff\xd8"))
