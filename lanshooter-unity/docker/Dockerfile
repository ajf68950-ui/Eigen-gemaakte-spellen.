# Frontline Forge (Unity) dedicated server voor Docker / ZimaOS.
#
# Eerst in Unity bouwen: menu Frontline Forge > Bouw Linux-server (Docker).
# Dat maakt Builds/LinuxServer/ in de projectmap. Dan, vanuit de projectmap:
#   docker build -f docker/Dockerfile -t frontline-forge-unity-server .
#
# Klein en zonder videokaart: Unity draait als "dedicated server" (geen beeld).
FROM ubuntu:24.04

RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates libstdc++6 \
 && rm -rf /var/lib/apt/lists/* \
 && useradd -m -u 1000 ffserver

WORKDIR /srv/frontline-forge
COPY Builds/LinuxServer/ ./
RUN chmod +x ./FrontlineForgeServer && chown -R ffserver:ffserver /srv/frontline-forge
USER ffserver

# Instellingen (zie README). Leeg admin-wachtwoord = admin uit.
ENV LANSHOOTER_PORT=8832 \
    LANSHOOTER_MAP=dagbesteding \
    LANSHOOTER_BOTS=0 \
    LANSHOOTER_NAME="Frontline Forge server" \
    LANSHOOTER_TEAM1="Team 1" \
    LANSHOOTER_TEAM2="Team 2" \
    LANSHOOTER_ADMIN_PASSWORD=""

EXPOSE 8832/udp
ENTRYPOINT ["./FrontlineForgeServer", "-batchmode", "-nographics", "-logFile", "-"]
