FROM python:3.11-slim
WORKDIR /app
RUN pip install --no-cache-dir sympy==1.13.1 mpmath==1.3.0
COPY engine.py worker.py server.py ./
USER 65534:65534
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1
EXPOSE 8080
CMD ["python", "-B", "server.py"]
