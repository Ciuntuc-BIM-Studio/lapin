# lapin-viewer 4
extends Node
## The live link with Lapin (docs/plan-godot-live.md, L1): finds the engine that has this viewer's project open, follows its
## changes, and asks for the elements that changed as GLB, which main.gd swaps into the scene by GlobalId.
##
## Finding Lapin: the engines on 127.0.0.1 (47810 for development, 14912… for the desktop app, or --live-port N) are asked
## for their render links; the one with a link to Godot writing this viewer's GLB is this project's. The engine's frames are
## binary (BinaryFrame: "LPF1", the header's length, the JSON header, the arrays); a diff's header names what changed.

const PORTS := [47810, 14912, 14913, 14914, 14915, 14916, 14917, 14918, 14919, 14920, 14921]
const GATHER := 0.25
const PROBE_TIMEOUT := 2.0
const RETRY := 4.0

signal status_changed(text: String)

var main: Node3D
var port_given := 0

var _peer: WebSocketPeer
var _port := 0
var _probes := {} # port -> {peer, since, asked}
var _retry_at := 0.0
var _next_id := 100
var _pending := {} # id -> {kind, ids}
var _changed := {}
var _removed := {}
var _gather_until := 0.0
var _busy := false
var _link: Dictionary = {}
var connected := false


func _ready() -> void:
	_retry_at = 0.0


func _process(_delta: float) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	if _peer == null:
		_probe(now)
		return
	_peer.poll()
	match _peer.get_ready_state():
		WebSocketPeer.STATE_OPEN:
			while _peer.get_available_packet_count() > 0:
				_frame(_peer.get_packet())
			if not _busy and not _changed.is_empty() and now >= _gather_until:
				_export_changed()
		WebSocketPeer.STATE_CLOSED:
			_lost()


# ------------------------------------------------------------ finding Lapin

func _new_peer() -> WebSocketPeer:
	var p := WebSocketPeer.new()
	# A whole model's GLB comes in one frame.
	p.inbound_buffer_size = 1 << 28
	p.max_queued_packets = 8192
	return p


func _probe(now: float) -> void:
	if _probes.is_empty():
		if now < _retry_at or main.glb_path == "":
			return
		for port in ([port_given] if port_given > 0 else PORTS):
			var p := _new_peer()
			if p.connect_to_url("ws://127.0.0.1:%d/ws" % port) == OK:
				_probes[port] = {"peer": p, "since": now, "asked": false}
		_retry_at = now + RETRY
		return
	for port in _probes.keys():
		var pr: Dictionary = _probes[port]
		var p: WebSocketPeer = pr.peer
		p.poll()
		var st := p.get_ready_state()
		if st == WebSocketPeer.STATE_OPEN and not pr.asked:
			p.send_text(JSON.stringify({"id": 1, "method": "doc.query", "params": {"name": "render.links", "args": {}}}))
			pr.asked = true
		if st == WebSocketPeer.STATE_OPEN:
			while p.get_available_packet_count() > 0:
				var msg := _decode(p.get_packet())
				if msg.is_empty() or msg.get("id") != 1:
					continue
				var link := _our_link(msg.get("result", {}))
				if not link.is_empty():
					_adopt(port, p, link)
					return
				p.close()
				_probes.erase(port)
				break
		if st == WebSocketPeer.STATE_CLOSED or now - pr.since > PROBE_TIMEOUT:
			p.close()
			_probes.erase(port)


func _our_link(result) -> Dictionary:
	if not (result is Dictionary):
		return {}
	var mine: String = String(main.glb_path).simplify_path()
	for l in result.get("links", []):
		if l is Dictionary and l.get("target", "") == "godot" and String(l.get("path", "")).replace("\\", "/").simplify_path() == mine:
			return l
	return {}


func _adopt(port: int, p: WebSocketPeer, link: Dictionary) -> void:
	for other in _probes.keys():
		if other != port:
			(_probes[other].peer as WebSocketPeer).close()
	_probes.clear()
	_peer = p
	_port = port
	_link = link
	connected = true
	_say("Live with Lapin (port %d)" % port)
	print("live: connected to the engine on port %d" % port)
	# The file may be older than the model (changes not saved yet): the whole model once, from the engine.
	_export_all()


func _lost() -> void:
	if connected:
		print("live: the engine went away")
	_peer = null
	connected = false
	_busy = false
	_pending.clear()
	_changed.clear()
	_removed.clear()
	_retry_at = Time.get_ticks_msec() / 1000.0 + RETRY
	_say("File only (Lapin not found; looking again)")


# ------------------------------------------------------------ frames

## A frame's message, its buffers resolved to byte arrays ({"$buf", "n", "t"} → {"bytes": PackedByteArray} for "u8").
func _decode(raw: PackedByteArray) -> Dictionary:
	if raw.size() < 8:
		var text := raw.get_string_from_utf8()
		var t = JSON.parse_string(text)
		return t if t is Dictionary else {}
	if raw.slice(0, 4).get_string_from_ascii() != "LPF1":
		var t2 = JSON.parse_string(raw.get_string_from_utf8())
		return t2 if t2 is Dictionary else {}
	var hlen := raw.decode_u32(4)
	var parsed = JSON.parse_string(raw.slice(8, 8 + hlen).get_string_from_utf8())
	if not (parsed is Dictionary):
		return {}
	parsed["_raw"] = raw
	parsed["_base"] = 8 + hlen
	return parsed


func _bytes(msg: Dictionary, ref) -> PackedByteArray:
	if not (ref is Dictionary) or not ref.has("$buf"):
		return PackedByteArray()
	var start: int = msg._base + int(ref["$buf"])
	return (msg._raw as PackedByteArray).slice(start, start + int(ref["n"]))


func _frame(raw: PackedByteArray) -> void:
	var msg := _decode(raw)
	if msg.is_empty():
		return
	if msg.get("event") == "diff":
		_diff(msg.get("data", {}))
	elif msg.has("id") and msg.id != null and _pending.has(int(msg.id)):
		# JSON numbers come as floats: the request's id is an int.
		var rid := int(msg.id)
		var what: Dictionary = _pending[rid]
		_pending.erase(rid)
		_busy = false
		if msg.get("error"):
			print("live: the engine refused (%s)" % str(msg.error))
			return
		if what.kind == "links":
			var link := _our_link(msg.get("result", {}))
			if link.is_empty():
				_peer.close()
				_lost()
			else:
				_link = link
				_export_all()
			return
		var data := _bytes(msg, (msg.get("result", {}) as Dictionary).get("data"))
		if data.is_empty():
			return
		if what.kind == "all":
			main.load_buffer(data, "Live from Lapin")
		else:
			main.apply_live(data, what.ids, what.removed)
			_say("Live with Lapin (port %d) · %d element(s) updated at %s" % [_port, what.ids.size() + what.removed.size(), Time.get_time_string_from_system()])


func _diff(d) -> void:
	if not (d is Dictionary):
		return
	if d.get("reset", false):
		# Another project, or this one opened again: is it still ours?
		var path: String = (d.get("state", {}) as Dictionary).get("path", "") if d.get("state") is Dictionary else ""
		_changed.clear()
		_removed.clear()
		if path == "":
			return
		_send("doc.query", {"name": "render.links", "args": {}}, {"kind": "links"})
		return
	for r in d.get("render", []):
		if r is Dictionary and r.has("nodeId"):
			_changed[r.nodeId] = true
			_removed.erase(r.nodeId)
	for id in d.get("renderRemoved", []) + d.get("removedNodes", []):
		_removed[id] = true
		_changed.erase(id)
	if not _changed.is_empty() or not _removed.is_empty():
		_gather_until = Time.get_ticks_msec() / 1000.0 + GATHER
		if _changed.is_empty():
			# Only removals: nothing to ask the engine for.
			main.apply_live(PackedByteArray(), [], _removed.keys())
			_removed.clear()


# ------------------------------------------------------------ requests

func _options() -> Dictionary:
	# The realistic look the interface gave the link (L5): its plants and drawn textures, as the link's file has them.
	var o := {"format": "glb", "binary": true, "realistic": true, "plants": _link.get("plants", "realistic")}
	for k in ["origin", "phase", "viewId", "lights"]:
		if _link.get(k) != null:
			o[k] = _link[k]
	return o


func _send(method: String, params: Dictionary, what: Dictionary) -> void:
	_next_id += 1
	_pending[_next_id] = what
	_busy = true
	_peer.send_text(JSON.stringify({"id": _next_id, "method": method, "params": params}))


func _export_all() -> void:
	var o := _options()
	for k in ["cameras", "sun", "sunDate", "sunHour", "flat"]:
		if _link.get(k) != null:
			o[k] = _link[k]
	_send("project.exportMesh", o, {"kind": "all"})


func _export_changed() -> void:
	var ids := _changed.keys()
	var removed := _removed.keys()
	_changed.clear()
	_removed.clear()
	var o := _options()
	o["ids"] = ids
	_send("project.exportMesh", o, {"kind": "some", "ids": ids, "removed": removed})


func _say(text: String) -> void:
	status_changed.emit(text)
