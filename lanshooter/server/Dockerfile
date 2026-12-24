# LanShooter dedicated server (headless, geen videokaart nodig).
# Bouwen vanuit de map lanshooter/:
#   docker build -f server/Dockerfile -t lanshooter-server .
# Starten:
#   docker run -d --name lanshooter -p 8832:8832/udp lanshooter-server

ARG GODOT_VERSION=4.8

# --- stap 1: Godot binary ophalen
FROM debian:bookworm-slim AS godot
ARG GODOT_VERSION
RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates curl unzip \
 && rm -rf /var/lib/apt/lists/*
RUN curl -fsSL -o /tmp/godot.zip \
      "https://github.com/godotengine/godot/releases/download/${GODOT_VERSION}-stable/Godot_v${GODOT_VERSION}-stable_linux.x86_64.zip" \
 && unzip -q /tmp/godot.zip -d /tmp \
 && mv "/tmp/Godot_v${GODOT_VERSION}-stable_linux.x86_64" /usr/local/bin/godot \
 && chmod +x /usr/local/bin/godot

# --- stap 2: kleine runtime-image
FROM debian:bookworm-slim
RUN useradd --create-home --uid 1000 lanshooter
COPY --from=godot /usr/local/bin/godot /usr/local/bin/godot
COPY --chown=lanshooter:lanshooter . /game
USER lanshooter
WORKDIR /game
# Resources importeren tijdens het bouwen, zodat de server direct kan starten.
RUN godot --headless --path /game --import || true

ENV LANSHOOTER_PORT=8832 \
    LANSHOOTER_NAME="LanShooter server"
EXPOSE 8832/udp
CMD ["sh", "-c", "exec godot --headless --path /game res://server/server_main.tscn"]
