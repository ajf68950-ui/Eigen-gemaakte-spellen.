extends Node
## Netwerk-basis voor LanShooter (autoload "Network").
## ENet over UDP. De server is de baas (server-authoritative): clients sturen
## alleen input, de server rekent alles uit en stuurt snapshots terug.

signal connected_to_server
signal connection_failed
signal server_disconnected

const DEFAULT_PORT := 8832
const MAX_PER_TEAM := 12            # 12 vs 12
const MAX_CLIENTS := 32             # 24 spelers + ruimte voor spectators (GOK: 8 spectators genoeg)
const SNAPSHOT_RATE := 20.0         # snapshots per seconde van server naar clients (GOK, later tunen)

var is_server := false
var port := DEFAULT_PORT
var server_name := "LanShooter server"
var player_name := "Speler"
var want_spectator := false
var wanted_team_name := ""        # optioneel: eigen naam voor je team
var bot_stances := false            # testbots wisselen steeds van houding
var bot_mode := false               # testmodus: client loopt zelf rondjes en logt wat hij ziet


func _ready() -> void:
	multiplayer.connected_to_server.connect(func(): connected_to_server.emit())
	multiplayer.connection_failed.connect(func(): connection_failed.emit())
	multiplayer.server_disconnected.connect(func(): server_disconnected.emit())


func start_server(p: int) -> Error:
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_server(p, MAX_CLIENTS)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	_lock_down_relay()
	is_server = true
	port = p
	return OK


func join_server(address: String, p: int) -> Error:
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_client(address, p)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	_lock_down_relay()
	is_server = false
	port = p
	return OK


func leave() -> void:
	if multiplayer.multiplayer_peer:
		multiplayer.multiplayer_peer.close()
	multiplayer.multiplayer_peer = null
	is_server = false


## Ping naar de server in ms (alleen op client).
func get_ping_ms() -> int:
	var enet := multiplayer.multiplayer_peer as ENetMultiplayerPeer
	if enet == null or is_server:
		return 0
	var sp := enet.get_peer(1)
	if sp == null:
		return 0
	return int(sp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME))


## Leest "--sleutel=waarde" en "--vlag" na de "--" op de commandoregel.
func parse_args() -> Dictionary:
	var out := {}
	for a in OS.get_cmdline_user_args():
		if not a.begins_with("--"):
			continue
		var kv := a.substr(2).split("=", true, 1)
		out[kv[0]] = kv[1] if kv.size() > 1 else true
	return out


## Waarde uit args, anders uit omgevingsvariabele (handig voor Docker), anders standaard.
func setting(args: Dictionary, key: String, env: String, fallback: Variant) -> Variant:
	if args.has(key):
		return args[key]
	var e := OS.get_environment(env)
	if e != "":
		return e
	return fallback


func _lock_down_relay() -> void:
	# Clients mogen elkaar niet rechtstreeks RPC'en; alles gaat via de server.
	var sm := multiplayer as SceneMultiplayer
	if sm:
		sm.server_relay = false
