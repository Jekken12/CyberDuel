FROM python:3.12.12-slim-bookworm
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1 \
    DEEPFACE_BACKEND_ENGINE=onnx DEEPFACE_ONNX_PROVIDERS=cpu \
    DEEPFACE_HOME=/var/lib/deepface OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1
WORKDIR /srv/cyberduel
COPY requirements.txt .
RUN --mount=type=cache,id=cyberduel-python312,target=/root/.cache/pip \
    (pip install --disable-pip-version-check --no-index --find-links=/root/.cache/pip -r requirements.txt 2>/dev/null \
     || pip install --disable-pip-version-check -r requirements.txt) && pip check
RUN install -d -o 10001 -g 10001 ${DEEPFACE_HOME}/.deepface/weights
COPY app app
COPY migrations migrations
COPY tests tests
USER 10001:10001
CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000", "--no-access-log"]
