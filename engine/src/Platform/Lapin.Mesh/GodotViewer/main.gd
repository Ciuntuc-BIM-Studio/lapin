# lapin-viewer 3
extends Node3D
## Lapin's viewer for Godot (docs/plan-render-bridge.md, Godot target). Lapin writes this project beside the GLB a
## Send to renderer link to Godot keeps up to date; it shows that GLB and reloads it after each save in Lapin.
## The file it shows: --glb <path> after "--" on the command line, else lapin.cfg's [lapin] glb (beside this file),
## else the last file opened with Open… . The panel (panel.gd) holds the controls; H hides it.
##
##   godot --path <this folder> -- [--glb <path>] [--shot <png> --frames N] [--view sw|se|ne|nw|eye|top]
##
## Mouse: left drag orbits, right or middle drag pans, wheel zooms, a click picks an element. Keys: W A S D Q E move,
## F frames the model, 1–6 preset views, H the panel, P a screenshot, V walks in first person (Esc or V leaves).
## With Lapin open on the same project, the scene follows each change live (live.gd, docs/plan-godot-live.md); without
## it, the viewer reloads the file after each save. --live-port N names the engine's port, --no-live keeps to the file.

const VERSION := 3
const SETTINGS := "user://settings.cfg"
const ID_TAIL := "\\[([0-9A-Za-z_$]{22})\\]$"

signal loaded(info: Dictionary)
signal picked(info: Dictionary)

var glb_path := ""
var shot_path := ""
var shot_frames := 240
var start_view := "sw"
var frame_on := ""
var shot_panel := false
var test_walk := false
var test_ahead := 0.0
var test_door := ""
var test_no_lantern := false
var shot_pick := Vector2(-1, -1)
var auto_reload := true
var live: Node
var live_port := 0
var no_live := false
var live_shot := ""
var live_shot_at := -1
var live_updates := 0
var elements := {} # GlobalId -> its node

var model: Node3D
var model_aabb := AABB(Vector3(-10, 0, -10), Vector3(20, 10, 20))
var last_stamp := [0, -1]
var probe := [0, -1]
var poll := 0.0
var frames := 0
var reloads := 0
var info := {}
var storeys: Array[Node3D] = []
var cameras: Array[Camera3D] = []
var lights: Array[Light3D] = []
var lapin_sun_basis: Variant = null
var collide_queue: Array[MeshInstance3D] = []
var selected: Node3D
var id_tail := RegEx.new()

var camera: Camera3D
var sun: DirectionalLight3D
var env: Environment
var sky_mat: ProceduralSkyMaterial
var ground: MeshInstance3D
var ground_mat: StandardMaterial3D
var highlight: StandardMaterial3D
var panel: Control

# What the panel sets, kept between runs.
var settings := {
	"use_lapin_sun": true, "sun_azimuth": 220.0, "sun_elevation": 38.0, "sun_energy": 2.2, "sun_kelvin": 5200.0,
	"shadows": true, "exposure": 1.0, "sky_energy": 1.0, "gi": true, "ao": true, "ssil": true, "glow": true,
	"fog": 0.004, "ground": true, "ground_color": Color(0.36, 0.40, 0.28), "fov": 50.0, "quality": 2,
	"move_speed": 8.0, "panel": true, "last_glb": "",
	"eye_height": 1.65, "walk_speed": 1.6, "gravity": true, "through_doors": true, "lantern": true,
}

# First-person walk: a capsule that stands on the model's floors, stopped by its walls, climbing steps up to STEP.
const STEP := 0.4
const DOOR_LAYER := 2
var walker: CharacterBody3D
var walking := false
var walk_yaw := 0.0
var walk_pitch := 0.0
var fall := 0.0
var crosshair: Label
var walk_hint: Label
var panel_was := true
var lantern: OmniLight3D
var skip_motion := 0

# Orbit state, kept across reloads so a save does not move the view.
var target := Vector3.ZERO
var yaw := deg_to_rad(-35.0)
var pitch := deg_to_rad(-15.0)
var distance := 60.0
var framed := false
var press_at := Vector2.ZERO
var dragged := false


func _ready() -> void:
	id_tail.compile(ID_TAIL)
	_load_settings()
	_read_args()
	_build_world()
	panel = preload("res://panel.gd").new()
	panel.main = self
	var layer := CanvasLayer.new()
	layer.add_child(panel)
	add_child(layer)
	panel.visible = settings.panel
	apply_settings()
	load_model()
	if not no_live:
		live = preload("res://live.gd").new()
		live.main = self
		live.port_given = live_port
		live.status_changed.connect(func(t): panel.set_live(t))
		add_child(live)


# ------------------------------------------------------------ setup

func _read_args() -> void:
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		var a: String = args[i]
		var v: String = args[i + 1] if i + 1 < args.size() else ""
		match a:
			"--glb": glb_path = v; i += 1
			"--shot": shot_path = v; i += 1
			"--frames": shot_frames = int(v); i += 1
			"--view": start_view = v; i += 1
			"--frame-on": frame_on = v; i += 1
			"--shot-panel": shot_panel = true
			"--walk": test_walk = true
			"--walk-ahead": test_ahead = float(v); i += 1
			"--walk-door": test_door = v; test_walk = true; i += 1
			"--no-lantern": test_no_lantern = true
			"--live-port": live_port = int(v); i += 1
			"--no-live": no_live = true
			"--live-shot": live_shot = v; i += 1
			"--pick": shot_pick = Vector2(float(v.get_slice(",", 0)), float(v.get_slice(",", 1))); i += 1
		i += 1
	if glb_path == "":
		glb_path = _configured_glb()
	if glb_path == "":
		glb_path = settings.last_glb


## lapin.cfg, written by Lapin beside this project: the GLB relative to this folder, and absolute as a fallback.
func _configured_glb() -> String:
	var cfg := ConfigFile.new()
	if cfg.load("res://lapin.cfg") != OK:
		return ""
	var rel: String = cfg.get_value("lapin", "glb", "")
	if rel != "":
		var p := ProjectSettings.globalize_path("res://").path_join(rel).simplify_path()
		if FileAccess.file_exists(p):
			return p
	return cfg.get_value("lapin", "glb_absolute", "")


func _load_settings() -> void:
	var cfg := ConfigFile.new()
	if cfg.load(SETTINGS) != OK:
		return
	for k in settings.keys():
		settings[k] = cfg.get_value("viewer", k, settings[k])


func save_settings() -> void:
	var cfg := ConfigFile.new()
	for k in settings.keys():
		cfg.set_value("viewer", k, settings[k])
	cfg.save(SETTINGS)


func _build_world() -> void:
	sky_mat = ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.32, 0.47, 0.72)
	sky_mat.sky_horizon_color = Color(0.72, 0.78, 0.86)
	sky_mat.ground_horizon_color = Color(0.62, 0.66, 0.70)
	sky_mat.ground_bottom_color = Color(0.30, 0.30, 0.28)
	var sky := Sky.new()
	sky.sky_material = sky_mat

	env = Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.ssao_radius = 1.5
	env.ssao_intensity = 2.0
	env.sdfgi_use_occlusion = true
	env.sdfgi_min_cell_size = 0.1
	env.glow_intensity = 0.3
	env.fog_light_color = Color(0.72, 0.78, 0.86)
	env.fog_sky_affect = 0.2
	var world := WorldEnvironment.new()
	world.environment = env
	add_child(world)

	sun = DirectionalLight3D.new()
	sun.name = "ViewerSun"
	sun.directional_shadow_max_distance = 250.0
	sun.directional_shadow_blend_splits = true
	add_child(sun)

	ground = MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(4000, 4000)
	ground.mesh = plane
	ground_mat = StandardMaterial3D.new()
	ground_mat.roughness = 0.95
	ground.material_override = ground_mat
	ground.name = "Ground"
	add_child(ground)
	# The ground stops a walker even when it is hidden.
	var ground_body := StaticBody3D.new()
	var ground_shape := CollisionShape3D.new()
	ground_shape.shape = WorldBoundaryShape3D.new()
	ground_body.add_child(ground_shape)
	ground.add_child(ground_body)

	walker = CharacterBody3D.new()
	walker.name = "Walker"
	walker.collision_layer = 0
	walker.floor_snap_length = STEP + 0.05
	walker.floor_max_angle = deg_to_rad(50)
	walker.safe_margin = 0.02
	var capsule := CollisionShape3D.new()
	var cs := CapsuleShape3D.new()
	cs.radius = 0.25
	cs.height = 1.75
	capsule.shape = cs
	capsule.position.y = cs.height / 2.0
	walker.add_child(capsule)
	# A lantern the walker carries: rooms without lights of their own are not black.
	lantern = OmniLight3D.new()
	lantern.omni_range = 14.0
	lantern.light_energy = 1.4
	lantern.light_color = Color(1.0, 0.92, 0.8)
	lantern.shadow_enabled = false
	lantern.position.y = 1.9
	walker.add_child(lantern)

	var overlay := CanvasLayer.new()
	crosshair = Label.new()
	crosshair.text = "+"
	crosshair.add_theme_font_size_override("font_size", 28)
	crosshair.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	crosshair.add_theme_constant_override("outline_size", 4)
	crosshair.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	crosshair.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	crosshair.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	crosshair.visible = false
	overlay.add_child(crosshair)
	walk_hint = Label.new()
	walk_hint.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	walk_hint.offset_top = -70
	walk_hint.offset_left = -500
	walk_hint.offset_right = 500
	walk_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	walk_hint.add_theme_font_size_override("font_size", 18)
	walk_hint.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	walk_hint.add_theme_constant_override("outline_size", 5)
	walk_hint.visible = false
	overlay.add_child(walk_hint)
	add_child(overlay)

	highlight = StandardMaterial3D.new()
	highlight.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	highlight.albedo_color = Color(1.0, 0.55, 0.1, 0.55)
	highlight.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	highlight.no_depth_test = false

	camera = Camera3D.new()
	camera.near = 0.05
	camera.far = 3000.0
	add_child(camera)


## Everything the panel sets, applied to the scene.
func apply_settings() -> void:
	var s := settings
	if s.use_lapin_sun and lapin_sun_basis != null:
		var dir: Vector3 = -(lapin_sun_basis as Basis).z
		s.sun_elevation = clamp(rad_to_deg(asin(clamp(-dir.y, -1.0, 1.0))), 0.0, 90.0)
		s.sun_azimuth = fposmod(rad_to_deg(atan2(-dir.x, -dir.z)), 360.0)
	sun.rotation = Vector3(deg_to_rad(-s.sun_elevation), deg_to_rad(s.sun_azimuth), 0)
	sun.light_energy = s.sun_energy
	sun.light_color = kelvin(s.sun_kelvin)
	sun.shadow_enabled = s.shadows
	env.tonemap_exposure = s.exposure
	env.background_energy_multiplier = s.sky_energy
	env.ambient_light_energy = s.sky_energy
	env.sdfgi_enabled = s.gi
	env.ssao_enabled = s.ao
	env.ssil_enabled = s.ssil
	env.glow_enabled = s.glow
	env.fog_enabled = s.fog > 0.0
	env.fog_density = s.fog
	ground.visible = s.ground
	ground_mat.albedo_color = s.ground_color
	camera.fov = s.fov
	_apply_quality(int(s.quality))


func _apply_quality(q: int) -> void:
	var vp := get_viewport()
	match q:
		0:
			vp.msaa_3d = Viewport.MSAA_DISABLED
			vp.scaling_3d_scale = 0.75
			RenderingServer.directional_shadow_atlas_set_size(2048, true)
			env.sdfgi_cascades = 2
		1:
			vp.msaa_3d = Viewport.MSAA_2X
			vp.scaling_3d_scale = 1.0
			RenderingServer.directional_shadow_atlas_set_size(4096, true)
			env.sdfgi_cascades = 4
		_:
			vp.msaa_3d = Viewport.MSAA_4X
			vp.scaling_3d_scale = 1.0
			RenderingServer.directional_shadow_atlas_set_size(8192, true)
			env.sdfgi_cascades = 6
	vp.screen_space_aa = Viewport.SCREEN_SPACE_AA_FXAA if q > 0 else Viewport.SCREEN_SPACE_AA_DISABLED


## A colour temperature as RGB (Tanner Helland's fit), for the sun's warmth.
static func kelvin(k: float) -> Color:
	var t: float = clamp(k, 1000.0, 40000.0) / 100.0
	var r: float = 255.0 if t <= 66.0 else 329.698727446 * pow(t - 60.0, -0.1332047592)
	var g: float = 99.4708025861 * log(t) - 161.1195681661 if t <= 66.0 else 288.1221695283 * pow(t - 60.0, -0.0755148492)
	var b: float = 255.0 if t >= 66.0 else (0.0 if t <= 19.0 else 138.5177312231 * log(t - 10.0) - 305.0447927307)
	return Color(clamp(r, 0, 255) / 255.0, clamp(g, 0, 255) / 255.0, clamp(b, 0, 255) / 255.0)


# ------------------------------------------------------------ the model

func open_file(path: String) -> void:
	glb_path = path
	settings.last_glb = path
	save_settings()
	framed = false
	load_model()


func load_model() -> void:
	if glb_path == "" or not FileAccess.file_exists(glb_path):
		info = {"file": glb_path.get_file(), "status": "Waiting for the file. In Lapin: File → Export → Send to renderer → Godot."}
		loaded.emit(info)
		return
	var t0 := Time.get_ticks_msec()
	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	var err := doc.append_from_file(glb_path, state)
	if err != OK:
		info = {"file": glb_path.get_file(), "status": "Could not read the file (error %d); waiting for the next write." % err}
		loaded.emit(info)
		return
	_show(doc.generate_scene(state) as Node3D, t0, glb_path.get_file())
	last_stamp = _stamp()
	probe = last_stamp


## A whole model from the live link (project.exportMesh's GLB), shown as a file would be.
func load_buffer(bytes: PackedByteArray, label: String) -> void:
	var t0 := Time.get_ticks_msec()
	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	if doc.append_from_buffer(bytes, "", state) != OK:
		print("live: could not read the model the engine sent")
		return
	_show(doc.generate_scene(state) as Node3D, t0, label)


func _show(scene: Node3D, t0: int, label: String) -> void:
	if scene == null:
		info = {"file": label, "status": "The file has no scene."}
		loaded.emit(info)
		return
	var hidden := _hidden_names()
	if model:
		model.queue_free()
	selected = null
	model = scene
	add_child(model)
	var stats := _adapt(model)
	model_aabb = _aabb(model)
	ground.position.y = _ground_level()
	_find_storeys()
	for n in storeys:
		n.visible = not hidden.has(String(n.name))
	_index_elements()
	reloads += 1
	if not framed:
		frame(start_view)
		framed = true
	apply_settings()
	if walking:
		_build_collisions(1000000)
	info = {
		"file": label, "path": glb_path, "meshes": stats.meshes, "triangles": stats.triangles,
		"ms": Time.get_ticks_msec() - t0, "load": reloads, "at": Time.get_time_string_from_system(),
		"status": "Load #%d at %s: %d meshes, %s triangles, %d ms" % [reloads, Time.get_time_string_from_system(), stats.meshes, _thousands(stats.triangles), Time.get_ticks_msec() - t0],
	}
	print("loaded %s: %d meshes, %d triangles, %d ms" % [label, stats.meshes, stats.triangles, info.ms])
	loaded.emit(info)
	picked.emit({})


## The viewer's ground: under the model, or at the top of a terrain the model has (a wide, low element: Lapin's
## terrain), so the ground goes on where the terrain ends and its edges do not float.
func _ground_level() -> float:
	var level := model_aabb.position.y - 0.02
	for mi in _all_meshes():
		var b := mi.global_transform * mi.get_aabb()
		if b.size.x > model_aabb.size.x * 0.8 and b.size.z > model_aabb.size.z * 0.8 and b.size.y < 5.0:
			level = b.end.y - 0.03
	return level


func _hidden_names() -> Dictionary:
	var d := {}
	for n in storeys:
		if is_instance_valid(n) and not n.visible:
			d[String(n.name)] = true
	return d


static func _thousands(n: int) -> String:
	var s := str(n)
	var out := ""
	while s.length() > 3:
		out = " " + s.substr(s.length() - 3) + out
		s = s.substr(0, s.length() - 3)
	return s + out


func _stamp() -> Array:
	var f := FileAccess.open(glb_path, FileAccess.READ)
	var n := f.get_length() if f else -1
	if f:
		f.close()
	return [FileAccess.get_modified_time(glb_path), n]


## Lapin's lights are in physical units (lux, candela) and Godot's relative: the sun gives the viewer's sun its direction
## (when "Lapin's sun" is on); the others are scaled into Godot's range. Glass and metals get tuned materials by name.
## Each mesh is queued for a collision shape, built a few per frame, so a click can pick its element.
func _adapt(root: Node, whole := true) -> Dictionary:
	var stats := {"meshes": 0, "triangles": 0}
	if whole:
		lapin_sun_basis = null
		lights.clear()
		cameras.clear()
		collide_queue.clear()
	var stack: Array[Node] = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		stack.append_array(n.get_children())
		if n is DirectionalLight3D:
			lapin_sun_basis = (n as DirectionalLight3D).global_basis
			n.visible = false
		elif n is OmniLight3D or n is SpotLight3D:
			# Lapin gives candela (lumens / 4π for a point): about 1 energy per 80 cd, within Godot's useful range,
			# reaching 16 m and fading as light does.
			var l := n as Light3D
			l.light_energy = clamp(l.light_energy / 80.0, 0.3, 10.0)
			if l is OmniLight3D:
				(l as OmniLight3D).omni_range = 16.0
				(l as OmniLight3D).omni_attenuation = 1.0
			else:
				(l as SpotLight3D).spot_range = 16.0
			lights.append(l)
		elif n is Camera3D:
			cameras.append(n as Camera3D)
		elif n is MeshInstance3D:
			var mi := n as MeshInstance3D
			stats.meshes += 1
			collide_queue.append(mi)
			if mi.mesh:
				for s in mi.mesh.get_surface_count():
					var arr := mi.mesh.surface_get_arrays(s)
					var idx = arr[Mesh.ARRAY_INDEX]
					stats.triangles += (idx.size() if idx != null else (arr[Mesh.ARRAY_VERTEX] as PackedVector3Array).size()) / 3
					var m := mi.mesh.surface_get_material(s)
					if m is BaseMaterial3D:
						_tune(m as BaseMaterial3D)
	# A few lights cast shadows; many would cost too much.
	lights = lights.filter(func(x): return is_instance_valid(x))
	for l in lights:
		l.shadow_enabled = lights.size() <= 8
	if not lights.is_empty():
		print("lights: ", lights.size(), ", energy ", lights.map(func(x): return snappedf(x.light_energy, 0.1)))
	return stats


func _tune(m: BaseMaterial3D) -> void:
	var name := m.resource_name.to_lower()
	if m.albedo_color.a < 0.99 or name.contains("glass"):
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_DEPTH_PRE_PASS
		m.roughness = 0.05
		m.metallic_specular = 0.9
	elif name.contains("gilded") or name.contains("gold") or name.contains("copper") or name.contains("brass"):
		m.metallic = 0.85
		m.roughness = 0.35
	elif name.contains("marble") or name.contains("polished"):
		m.roughness = 0.3
	else:
		m.roughness = max(m.roughness, 0.8)


func _aabb(root: Node) -> AABB:
	var box := AABB()
	var first := true
	var stack: Array[Node] = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		stack.append_array(n.get_children())
		if n is MeshInstance3D and (n as MeshInstance3D).mesh:
			var b := (n as MeshInstance3D).global_transform * (n as MeshInstance3D).get_aabb()
			box = b if first else box.merge(b)
			first = false
	return box if not first else model_aabb


## Lapin's hierarchy: the project, the building, a group per storey, the elements ("Name [GlobalId]"). A flat link has no
## storey groups, and the panel then shows none.
func _find_storeys() -> void:
	storeys.clear()
	var level: Array[Node] = [model]
	for depth in 4:
		var groups: Array[Node3D] = []
		var next: Array[Node] = []
		for n in level:
			for c in n.get_children():
				if c is Node3D and not (c is Light3D or c is Camera3D or c is MeshInstance3D):
					next.append(c)
					if id_tail.search(String(c.name)) == null:
						groups.append(c)
		# The storeys' level: groups beside elements, or several groups under one building.
		if groups.size() > 1 and next.size() >= groups.size():
			var has_elements := false
			for g in groups:
				for c in g.get_children():
					if id_tail.search(String(c.name)) != null:
						has_elements = true
			if has_elements:
				storeys = groups
				return
		level = next


func set_storey_visible(n: Node3D, on: bool) -> void:
	n.visible = on
	if selected and not selected.is_visible_in_tree():
		select(null)


func show_all() -> void:
	var stack: Array[Node] = [model] if model else []
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		stack.append_array(n.get_children())
		if n is Node3D and not (n is DirectionalLight3D):
			(n as Node3D).visible = true
	panel.refresh_storeys()


func hide_selected() -> void:
	if selected:
		selected.visible = false
		select(null)


func isolate_selected() -> void:
	if selected == null or model == null:
		return
	var keep := selected
	var stack: Array[Node] = [model]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n == keep:
			continue
		if n is MeshInstance3D and not keep.is_ancestor_of(n):
			(n as Node3D).visible = false
		stack.append_array(n.get_children())


# ------------------------------------------------------------ picking

func _build_collisions(budget: int) -> void:
	while budget > 0 and not collide_queue.is_empty():
		var mi: MeshInstance3D = collide_queue.pop_back()
		budget -= 1
		if not is_instance_valid(mi) or mi.mesh == null:
			continue
		var shape := ConcavePolygonShape3D.new()
		shape.set_faces(mi.mesh.get_faces())
		var body := StaticBody3D.new()
		if _passable(mi):
			body.collision_layer = DOOR_LAYER
		var cs := CollisionShape3D.new()
		cs.shape = shape
		body.add_child(cs)
		mi.add_child(body)


## Doors and plants, which a walker may pass through (Pass through doors and plants).
func _passable(mi: Node) -> bool:
	var at := mi
	while at and at != model:
		var x = at.get_meta("extras") if at.has_meta("extras") else null
		if x is Dictionary:
			if x.get("kind", "") == "plant" or str(x.get("ifcClass", "")) in ["IfcDoor", "IfcDoorStandardCase"]:
				return true
		at = at.get_parent()
	return false


func _all_meshes() -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	var stack: Array[Node] = [model]
	while not stack.is_empty():
		var c: Node = stack.pop_back()
		stack.append_array(c.get_children())
		if c is MeshInstance3D:
			out.append(c)
	return out


func pick(screen: Vector2) -> void:
	if model == null:
		return
	var from := camera.project_ray_origin(screen)
	var to := from + camera.project_ray_normal(screen) * 5000.0
	var space := get_world_3d().direct_space_state
	var exclude: Array[RID] = []
	for i in 16:
		var q := PhysicsRayQueryParameters3D.create(from, to)
		q.exclude = exclude
		var hit := space.intersect_ray(q)
		if hit.is_empty():
			select(null)
			return
		var body := hit.collider as Node3D
		var mi := body.get_parent() as Node3D
		if mi and mi.is_visible_in_tree():
			select(_element_of(mi))
			return
		exclude.append(hit.rid)
	select(null)


func _element_of(n: Node) -> Node3D:
	var at := n
	while at and at != model:
		if id_tail.search(String(at.name)) != null:
			return at as Node3D
		at = at.get_parent()
	return n as Node3D


func select(n: Node3D) -> void:
	if selected and is_instance_valid(selected):
		_overlay(selected, null)
	selected = n
	if n == null:
		if walking:
			walk_hint.text = _walk_help()
		picked.emit({})
		return
	_overlay(n, highlight)
	var name := String(n.name)
	if walking:
		walk_hint.text = "%s\n%s" % [name, _walk_help()]
	var m := id_tail.search(name)
	var d := {"name": name.substr(0, m.get_start()).strip_edges() if m else name, "globalId": m.get_string(1) if m else ""}
	var extras = n.get_meta("extras", {})
	if extras is Dictionary:
		for k in extras.keys():
			d[str(k)] = str(extras[k])
	picked.emit(d)


func _overlay(n: Node, mat: Material) -> void:
	var stack: Array[Node] = [n]
	while not stack.is_empty():
		var c: Node = stack.pop_back()
		stack.append_array(c.get_children())
		if c is MeshInstance3D:
			(c as MeshInstance3D).material_overlay = mat


# ------------------------------------------------------------ camera

func frame(view: String) -> void:
	var box := model_aabb
	# --frame-on "text": the elements whose name holds it, framed instead of the whole model (pictures for the guide and tests).
	if frame_on != "" and model:
		var found := false
		for n in model.find_children("*" + frame_on + "*", "", true, false):
			var b := _aabb(n)
			box = b if not found else box.merge(b)
			found = true
	target = box.get_center()
	distance = box.size.length() * 1.05
	match view:
		"sw": yaw = deg_to_rad(-35); pitch = deg_to_rad(-15)
		"se": yaw = deg_to_rad(35); pitch = deg_to_rad(-15)
		"ne": yaw = deg_to_rad(145); pitch = deg_to_rad(-15)
		"nw": yaw = deg_to_rad(-145); pitch = deg_to_rad(-15)
		"top": yaw = 0.0; pitch = deg_to_rad(-89)
		"eye":
			yaw = deg_to_rad(-25); pitch = deg_to_rad(8)
			distance = box.size.length() * 0.75
			target.y = box.position.y + min(12.0, box.size.y * 0.4)
	place_camera()


## A saved 3D view's camera from the GLB, taken as the orbit's start.
func use_camera(c: Camera3D) -> void:
	var fwd := -c.global_basis.z
	distance = max(5.0, (model_aabb.get_center() - c.global_position).length())
	target = c.global_position + fwd * distance
	pitch = asin(clamp(fwd.y, -1.0, 1.0))
	yaw = atan2(-fwd.x, -fwd.z)
	place_camera()


func place_camera() -> void:
	var dir := Vector3(sin(yaw) * cos(pitch), -sin(pitch), cos(yaw) * cos(pitch))
	camera.global_position = target + dir * distance
	camera.look_at(target, Vector3.UP)


# ------------------------------------------------------------ the loop

func _process(delta: float) -> void:
	frames += 1
	poll += delta
	if poll > 0.5:
		poll = 0.0
		if auto_reload:
			_watch()
	_build_collisions(8)
	_move(delta)
	if test_walk and frames == 60:
		await start_walk()
		if test_door != "":
			_walk_before(test_door)
	if live_shot != "" and frames == live_shot_at:
		save_shot(live_shot.get_basename() + "-%d.png" % live_updates)
	if shot_pick.x >= 0 and frames == shot_frames - 30:
		pick(shot_pick * get_viewport().get_visible_rect().size)
	if shot_path != "" and frames == shot_frames:
		_shot_and_quit()


func _shot_and_quit() -> void:
	await save_shot(shot_path, shot_panel)
	get_tree().quit()


## Lapin writes the file on another thread and moves it over the old one; it is read once its time and size stay the same
## for one poll (half a second).
func _watch() -> void:
	if glb_path == "" or not FileAccess.file_exists(glb_path):
		return
	# Live with Lapin, the file written at a save holds nothing the scene lacks.
	if live and live.connected:
		last_stamp = _stamp()
		probe = last_stamp
		return
	var now := _stamp()
	if now == last_stamp:
		return
	if now == probe:
		load_model()
	else:
		probe = now


func _move(delta: float) -> void:
	if walking:
		return
	var focus := get_viewport().gui_get_focus_owner()
	if focus is LineEdit or focus is TextEdit:
		return
	var v := Vector3.ZERO
	if Input.is_key_pressed(KEY_W): v -= camera.global_basis.z
	if Input.is_key_pressed(KEY_S): v += camera.global_basis.z
	if Input.is_key_pressed(KEY_A): v -= camera.global_basis.x
	if Input.is_key_pressed(KEY_D): v += camera.global_basis.x
	if Input.is_key_pressed(KEY_E): v += Vector3.UP
	if Input.is_key_pressed(KEY_Q): v -= Vector3.UP
	if v == Vector3.ZERO:
		return
	var speed: float = settings.move_speed * (3.0 if Input.is_key_pressed(KEY_SHIFT) else 1.0)
	target += v.normalized() * speed * delta
	place_camera()


func save_shot(path: String = "", with_panel := false) -> String:
	if path == "":
		var dir := glb_path.get_base_dir() if glb_path != "" else OS.get_system_dir(OS.SYSTEM_DIR_PICTURES)
		path = dir.path_join("%s-%s.png" % [glb_path.get_file().get_basename(), Time.get_datetime_string_from_system().replace(":", "-")])
	var was := panel.visible
	panel.visible = was and with_panel
	await RenderingServer.frame_post_draw
	var img := get_viewport().get_texture().get_image()
	panel.visible = was
	img.save_png(path)
	print("screenshot: ", path)
	return path


func _unhandled_input(event: InputEvent) -> void:
	if walking:
		_walk_input(event)
		return
	if event is InputEventKey and event.pressed and not event.echo and (event as InputEventKey).keycode == KEY_V:
		start_walk()
		return
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT:
			if mb.pressed:
				press_at = mb.position
				dragged = false
			elif not dragged:
				pick(mb.position)
		elif mb.pressed and mb.button_index == MOUSE_BUTTON_WHEEL_UP:
			distance = max(1.0, distance * 0.9)
			place_camera()
		elif mb.pressed and mb.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			distance = min(2000.0, distance * 1.1)
			place_camera()
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if mm.button_mask & MOUSE_BUTTON_MASK_LEFT:
			if (mm.position - press_at).length() > 4.0:
				dragged = true
			yaw -= mm.relative.x * 0.006
			pitch = clamp(pitch - mm.relative.y * 0.006, deg_to_rad(-89), deg_to_rad(89))
			place_camera()
		elif mm.button_mask & (MOUSE_BUTTON_MASK_RIGHT | MOUSE_BUTTON_MASK_MIDDLE):
			var k := distance * 0.0015
			target += (-camera.global_basis.x * mm.relative.x + camera.global_basis.y * mm.relative.y) * k
			place_camera()
	elif event is InputEventKey and event.pressed and not event.echo:
		match (event as InputEventKey).keycode:
			KEY_F: frame("sw")
			KEY_1: frame("sw")
			KEY_2: frame("se")
			KEY_3: frame("ne")
			KEY_4: frame("nw")
			KEY_5: frame("eye")
			KEY_6: frame("top")
			KEY_H:
				panel.visible = not panel.visible
				settings.panel = panel.visible
				save_settings()
			KEY_P: save_shot()
			KEY_ESCAPE: select(null)


# ------------------------------------------------------------ first-person walk

## Walks from what the view's centre looks at: standing on it when it is a floor, in front of it when it is a wall, on the
## ground under the view's target when it looks at nothing.
func start_walk() -> void:
	if walking or model == null:
		return
	_build_collisions(1000000)
	await get_tree().physics_frame
	var space := get_world_3d().direct_space_state
	var centre := get_viewport().get_visible_rect().size / 2.0
	var from := camera.project_ray_origin(centre)
	var dir := camera.project_ray_normal(centre)
	var q := PhysicsRayQueryParameters3D.create(from, from + dir * 5000.0, 1)
	var hit := space.intersect_ray(q)
	var stand := Vector3(target.x, ground.position.y, target.z)
	var flat := Vector3(dir.x, 0, dir.z)
	flat = flat.normalized() if flat.length() > 0.01 else Vector3.FORWARD
	if not hit.is_empty() and not model_aabb.grow(0.5).has_point(from):
		# Looking from outside: on the ground, a few steps before what the view looks at.
		var p: Vector3 = hit.position - flat * 4.0
		stand = Vector3(p.x, ground.position.y, p.z)
	elif not hit.is_empty():
		var p: Vector3 = hit.position
		if (hit.normal as Vector3).y > 0.6:
			stand = p
		else:
			p += (hit.normal as Vector3) * 0.6
			var down := space.intersect_ray(PhysicsRayQueryParameters3D.create(p + Vector3.UP * 0.1, p + Vector3.DOWN * 200.0, 1))
			stand = down.position if not down.is_empty() else Vector3(p.x, ground.position.y, p.z)
	walk_yaw = atan2(-flat.x, -flat.z)
	walk_pitch = 0.0
	fall = 0.0
	if walker.get_parent() == null:
		add_child(walker)
	walker.global_position = stand + Vector3.UP * 0.05
	walker.velocity = Vector3.ZERO
	walking = true
	lantern.visible = settings.lantern and not test_no_lantern
	panel_was = panel.visible
	panel.visible = false
	crosshair.visible = true
	walk_hint.visible = true
	walk_hint.text = _walk_help()
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	# Capturing the mouse moves it to the window's middle: the jump it reports is not a look.
	skip_motion = 3
	_place_walk_camera()


func stop_walk() -> void:
	if not walking:
		return
	walking = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	crosshair.visible = false
	walk_hint.visible = false
	panel.visible = panel_was
	# The orbit takes over from where the walker looked.
	var fwd := -camera.global_basis.z
	distance = 10.0
	target = camera.global_position + fwd * distance
	pitch = asin(clamp(fwd.y, -1.0, 1.0))
	yaw = atan2(-fwd.x, -fwd.z)
	place_camera()
	if walker.get_parent():
		remove_child(walker)


func _walk_help() -> String:
	return "Walking · mouse looks · W A S D walk · Shift runs · %s · click names what is under the cross · V or Esc leaves" % ("Space jumps" if settings.gravity else "E Q up, down")


func _walk_input(event: InputEvent) -> void:
	if test_walk and event is InputEventMouse:
		return
	if event is InputEventMouseMotion:
		if skip_motion > 0:
			return
		var mm := event as InputEventMouseMotion
		walk_yaw -= mm.relative.x * 0.0025
		walk_pitch = clamp(walk_pitch - mm.relative.y * 0.0025, deg_to_rad(-85), deg_to_rad(85))
	elif event is InputEventMouseButton and event.pressed and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		pick(get_viewport().get_visible_rect().size / 2.0)
	elif event is InputEventKey and event.pressed and not event.echo:
		match (event as InputEventKey).keycode:
			KEY_ESCAPE, KEY_V: stop_walk()
			KEY_P: save_shot()


func _physics_process(delta: float) -> void:
	if not walking:
		return
	if skip_motion > 0:
		skip_motion -= 1
	var fwd := Vector3(-sin(walk_yaw), 0, -cos(walk_yaw))
	var right := Vector3(cos(walk_yaw), 0, -sin(walk_yaw))
	var wish := Vector3.ZERO
	if Input.is_key_pressed(KEY_W): wish += fwd
	if Input.is_key_pressed(KEY_S): wish -= fwd
	if Input.is_key_pressed(KEY_D): wish += right
	if Input.is_key_pressed(KEY_A): wish -= right
	if test_ahead > 0.0:
		test_ahead -= delta
		wish += fwd
	var speed: float = settings.walk_speed * (2.5 if Input.is_key_pressed(KEY_SHIFT) else 1.0)
	var h := wish.normalized() * speed if wish != Vector3.ZERO else Vector3.ZERO
	if settings.gravity:
		walker.collision_mask = 1 if settings.through_doors else 1 | DOOR_LAYER
		if walker.is_on_floor():
			fall = -0.1
			if Input.is_key_pressed(KEY_SPACE):
				fall = 4.2
		else:
			fall -= 9.81 * delta
		walker.velocity = Vector3(h.x, fall, h.z)
	else:
		# Flying: no walls, no floors.
		walker.collision_mask = 0
		var up := 0.0
		if Input.is_key_pressed(KEY_E) or Input.is_key_pressed(KEY_SPACE): up += 1.0
		if Input.is_key_pressed(KEY_Q): up -= 1.0
		walker.velocity = Vector3(h.x, up * speed, h.z)
	var before := walker.global_position
	walker.move_and_slide()
	# A step: blocked on the floor, the walker tries again from up to STEP higher, and the floor snap sets it down.
	if settings.gravity and h != Vector3.ZERO and walker.is_on_floor() and walker.is_on_wall():
		var moved := Vector2(walker.global_position.x - before.x, walker.global_position.z - before.z).length()
		if moved < h.length() * delta * 0.5:
			var lift := Vector3.UP * STEP
			var ahead := h * delta * 2.0
			if not walker.test_move(walker.global_transform, lift) and not walker.test_move(walker.global_transform.translated(lift), ahead):
				walker.global_position += lift + ahead
				walker.apply_floor_snap()
	if walker.is_on_ceiling() and fall > 0.0:
		fall = 0.0
	# Fallen off the world: back on the ground.
	if walker.global_position.y < model_aabb.position.y - 30.0:
		walker.global_position = Vector3(walker.global_position.x, ground.position.y + 0.05, walker.global_position.z)
		fall = 0.0
	_place_walk_camera()


func _place_walk_camera() -> void:
	camera.global_position = walker.global_position + Vector3.UP * float(settings.eye_height)
	camera.rotation = Vector3(walk_pitch, walk_yaw, 0)


## Test: the walker 3 m outside the element named so (a door), facing it.
func _walk_before(name: String) -> void:
	for mi in _all_meshes():
		var el := _element_of(mi)
		if not String(el.name).begins_with(name):
			continue
		var box := mi.global_transform * mi.get_aabb()
		var c := box.get_center()
		var out := Vector3(c.x - model_aabb.get_center().x, 0, c.z - model_aabb.get_center().z)
		out = Vector3(signf(out.x), 0, 0) if box.size.x < box.size.z else Vector3(0, 0, signf(out.z))
		walker.global_position = Vector3(c.x, box.position.y + 0.05, c.z) + out * 3.0
		walk_yaw = atan2(out.x, out.z)
		print("walk before ", el.name, " at ", walker.global_position)
		return


# ------------------------------------------------------------ live

const NOT_ELEMENTS := ["IfcProject", "IfcSite", "IfcBuilding", "IfcBuildingStorey"]


## The extras' GlobalId of an element node (its own, not a storey's or the building's); "" for any other node.
func _gid(n: Node) -> String:
	if not n.has_meta("extras"):
		return ""
	var x = n.get_meta("extras")
	if not (x is Dictionary) or not x.has("globalId") or str(x.get("ifcClass", "")) in NOT_ELEMENTS:
		return ""
	return str(x.globalId)


## The topmost element nodes under root (an assembly's parts go with it), by GlobalId.
func _element_nodes(root: Node) -> Dictionary:
	var out := {}
	var stack: Array[Node] = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		var g := _gid(n)
		if g != "":
			out[g] = n
			continue
		stack.append_array(n.get_children())
	return out


func _index_elements() -> void:
	elements = _element_nodes(model) if model else {}


## The live link's answer: the elements named (ids) as GLB, swapped in by GlobalId at their place in the tree; removed freed.
func apply_live(bytes: PackedByteArray, ids: Array, removed: Array) -> void:
	if model == null:
		return
	var t0 := Time.get_ticks_msec()
	var was_selected := _gid(selected) if selected and is_instance_valid(selected) else ""
	for g in removed:
		if elements.has(g):
			var n: Node = elements[g]
			if is_instance_valid(n):
				n.queue_free()
			elements.erase(g)
	var swapped := 0
	if not bytes.is_empty():
		var doc := GLTFDocument.new()
		var state := GLTFState.new()
		if doc.append_from_buffer(bytes, "", state) != OK:
			print("live: could not read the elements the engine sent")
			return
		var scene := doc.generate_scene(state) as Node3D
		if scene == null:
			return
		# In the tree first, so each node's world placement is known when it moves.
		scene.visible = false
		add_child(scene)
		var fresh := _element_nodes(scene)
		for g in fresh.keys():
			var node: Node3D = fresh[g]
			var old: Node3D = elements.get(g)
			var parent: Node = old.get_parent() if old and is_instance_valid(old) else _storey_named(_storey_of(node))
			node.reparent(parent, true)
			if old and is_instance_valid(old):
				node.visible = old.visible
				old.queue_free()
			elements[g] = node
			_adapt(node, false)
			swapped += 1
		scene.queue_free()
		# Lights the swap removed or added: shadows by the count again.
		lights = lights.filter(func(x): return is_instance_valid(x))
		for l in lights:
			l.shadow_enabled = lights.size() <= 8
	if walking:
		_build_collisions(1000000)
	if was_selected != "" and elements.has(was_selected):
		select(elements[was_selected])
	elif selected and not is_instance_valid(selected):
		select(null)
	live_updates += 1
	if live_shot != "":
		live_shot_at = frames + 45
	print("live: %d element(s) swapped, %d removed, %d ms" % [swapped, removed.size(), Time.get_ticks_msec() - t0])


func _storey_of(n: Node) -> String:
	var x = n.get_meta("extras") if n.has_meta("extras") else {}
	return str(x.get("storey", "")) if x is Dictionary else ""


func _storey_named(name: String) -> Node:
	for st in storeys:
		if is_instance_valid(st) and (String(st.name) == name or String(st.name) == name.validate_node_name()):
			return st
	return model
