# Frontline Forge (Unreal) - dedicated server voor Docker op ZimaOS.
#
# Eerst de Linux-server bouwen op de Windows-pc (Scripts\Bouw-Linux-server.bat).
# Die zet de server in  Build\LinuxServer\ . Daarna, in de projectmap:
#   docker build -f docker/Dockerfile -t frontlineforge-unreal-server .
FROM ubuntu:24.04

RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates libicu74 \
 && rm -rf /var/lib/apt/lists/*

# Unreal weigert als root te draaien, dus een eigen gebruiker.
RUN useradd -m -u 1001 ff
WORKDIR /home/ff/server
COPY --chown=ff:ff Build/LinuxServer/ ./
RUN chmod +x FrontlineForgeServer.sh FrontlineForge/Binaries/Linux/FrontlineForgeServer* || true
USER ff

ENV LANSHOOTER_TEAM1="Team 1" \
    LANSHOOTER_TEAM2="Team 2" \
    LANSHOOTER_ADMIN_PASSWORD="" \
    LANSHOOTER_SCORE_LIMIT=50 \
    LANSHOOTER_ROUND_MINUTES=15 \
    LANSHOOTER_MAP=dagbesteding

EXPOSE 8832/udp
ENTRYPOINT ["./FrontlineForgeServer.sh", "/Game/Maps/Dagbesteding", "-port=8832", "-log", "-unattended"]
