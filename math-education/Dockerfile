FROM python:3.11-slim
WORKDIR /app
COPY library.py server.py corpus.json ./
RUN python library.py && chmod 444 library.sqlite corpus.json
USER 65534:65534
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1
CMD ["python", "-B", "server.py"]
