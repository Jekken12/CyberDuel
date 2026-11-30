import time
import unittest
from types import SimpleNamespace
from unittest.mock import patch

import jwt
from cryptography.hazmat.primitives.asymmetric import rsa
from fastapi import HTTPException
from fastapi.security import HTTPAuthorizationCredentials
from pydantic import ValidationError

from app.auth import AUDIENCE, CLIENT_ID, ISSUER, PROFILE_SCOPE, authenticate
from app.profiles import ProfileUpdate


class AuthenticationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
        cls.other = rsa.generate_private_key(public_exponent=65537, key_size=2048)

    def authenticate_with(self, signer=None, **override):
        now = int(time.time())
        claims = dict(iss=ISSUER, aud=AUDIENCE, azp=CLIENT_ID, sub="test-user",
                      typ="Bearer", preferred_username="Operator", scope=PROFILE_SCOPE,
                      exp=now + 60, iat=now - 5)
        claims.update(override)
        signed = jwt.encode(claims, signer or self.key, algorithm="RS256", headers={"kid": "test"})
        with patch("app.auth.jwks.get_signing_key_from_jwt", return_value=SimpleNamespace(key=self.key.public_key())):
            return authenticate(HTTPAuthorizationCredentials(scheme="Bearer", credentials=signed))

    def test_returns_stable_subject_from_valid_access_token(self):
        self.assertEqual(self.authenticate_with().subject, "test-user")

    def test_uses_only_signed_session_and_otp_claims(self):
        player = self.authenticate_with(sid="session-one", amr=["pwd", "otp"])
        self.assertEqual(player.session_id, "session-one")
        self.assertTrue(player.otp_verified)
        self.assertFalse(self.authenticate_with(acr="2", amr="otp").otp_verified)
        self.assertIsNone(self.authenticate_with().session_id)

    def test_rejects_expired_wrong_issuer_wrong_audience_and_tampered_signature(self):
        for args in ({"exp": int(time.time()) - 1}, {"iss": "https://example.invalid"},
                     {"aud": "other-api"}, {"signer": self.other}):
            with self.subTest(check=list(args)), self.assertRaises(HTTPException) as error:
                self.authenticate_with(**args)
            self.assertEqual(error.exception.status_code, 401)

    def test_rejects_missing_permission_or_wrong_token_type(self):
        for args in ({"scope": "openid"}, {"azp": "other-client"}, {"typ": "ID"}):
            with self.subTest(check=list(args)), self.assertRaises(HTTPException) as error:
                self.authenticate_with(**args)
            self.assertEqual(error.exception.status_code, 403)

    def test_rejects_client_managed_verification_and_statistics(self):
        with self.assertRaises(ValidationError):
            ProfileUpdate.model_validate({"alias": "Prueba", "face_status": "verified", "wins": 99})
