extends Node
## Startpunt van de dedicated server (headless, geen scherm, geen videokaart nodig).
## Instellen via commandoregel (na "--") of omgevingsvariabelen (Docker):
##   --port=8832          LANSHOOTER_PORT
##   --name="Mijn server" LANSHOOTER_NAME
##   --mode=redding       LANSHOOTER_MODE           team, redding, vlag, zones, laatste of overdrive
##   --bots=7             LANSHOOTER_BOTS           in alle modi behalve team
##   --score=7            LANSHOOTER_SCORE_LIMIT    in redding, vlag, zones en laatste
##   --frags=30           LANSHOOTER_FRAG_LIMIT     alleen in Overdrive
##   --minutes=10         LANSHOOTER_ROUND_MINUTES  lengte van een ronde, niet in team


func _ready() -> void:
	var args := Network.parse_args()
	var port := int(Network.setting(args, "port", "LANSHOOTER_PORT", Network.DEFAULT_PORT))
	Network.server_name = str(Network.setting(args, "name", "LANSHOOTER_NAME", "LanShooter server"))
	Engine.physics_ticks_per_second = 60
	Engine.max_fps = 60   # server hoeft niet harder te draaien dan de physics: spaart CPU
	var err := Network.start_server(port)
	if err != OK:
		printerr("[server] kan UDP-poort %d niet openen (fout %d)" % [port, err])
		get_tree().quit(1)
		return
	print("[server] '%s' luistert op UDP-poort %d (max %d verbindingen, %d per team)" % [
		Network.server_name, port, Network.MAX_CLIENTS, Network.MAX_PER_TEAM])
	get_tree().change_scene_to_file.call_deferred("res://net/game.tscn")
