# Built from the repo root (see docker-compose.yml) so the image can include shared/ and db/.
FROM python:3.11-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PYTHONPATH=/app

WORKDIR /app

COPY backend/requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY backend/alembic.ini .
COPY backend/app ./app
# Shared validation rules (ADR-002), imported by the API as `shared`
COPY shared ./shared
# Migrations: alembic.ini finds them at /app/../db/migrations
COPY db/migrations /db/migrations

EXPOSE 8000

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8000"]
