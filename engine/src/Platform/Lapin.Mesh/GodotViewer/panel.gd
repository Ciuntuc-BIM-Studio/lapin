# lapin-viewer 3
extends PanelContainer
## The viewer's controls (main.gd holds the scene): the file and its reloads, the views and the GLB's cameras, the sun,
## the sky and light, the ground, the storeys, the picked element, the quality and a screenshot. Built in code, so the
## project stays a few text files Lapin can write. Every change is kept in user://settings.cfg.

var main: Node3D
var status: Label
var live_label: Label
var auto_check: CheckBox
var camera_pick: OptionButton
var storey_box: VBoxContainer
var element_box: VBoxContainer
var element_text: Label
var sliders := {}
var checks := {}
var file_dialog: FileDialog


func _ready() -> void:
	get_viewport().size_changed.connect(_fit)
	_fit()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.11, 0.12, 0.14, 0.88)
	style.set_corner_radius_all(8)
	style.set_content_margin_all(10)
	add_theme_stylebox_override("panel", style)

	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(scroll)
	var box := VBoxContainer.new()
	box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	box.add_theme_constant_override("separation", 6)
	scroll.add_child(box)

	var title := Label.new()
	title.text = "Lapin · Godot viewer"
	title.add_theme_font_size_override("font_size", 17)
	box.add_child(title)

	# The file
	var file := _section(box, "File", true)
	status = Label.new()
	status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	status.add_theme_font_size_override("font_size", 12)
	status.modulate = Color(0.8, 0.84, 0.9)
	file.add_child(status)
	var row := _row(file)
	_button(row, "Reload", func(): main.load_model())
	_button(row, "Open…", _open)
	_button(row, "Screenshot", func(): _shot())
	auto_check = _check(file, "Reload when Lapin saves", main.auto_reload, func(on): main.auto_reload = on)
	live_label = Label.new()
	live_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	live_label.add_theme_font_size_override("font_size", 12)
	live_label.modulate = Color(0.55, 0.9, 0.6)
	live_label.text = "File only (looking for Lapin)"
	file.add_child(live_label)

	# Views
	var views := _section(box, "View", true)
	var grid := GridContainer.new()
	grid.columns = 4
	views.add_child(grid)
	for v in [["SW", "sw"], ["SE", "se"], ["NE", "ne"], ["NW", "nw"], ["Eye", "eye"], ["Top", "top"], ["Frame", "sw"]]:
		var view: String = v[1]
		_button(grid, v[0], func(): main.frame(view))
	camera_pick = OptionButton.new()
	camera_pick.item_selected.connect(_camera_chosen)
	views.add_child(camera_pick)
	_slider(views, "Field of view", "fov", 20, 100, 1, "°")
	_slider(views, "Move speed (W A S D Q E)", "move_speed", 1, 40, 0.5, " m/s")

	# Walk
	var walk := _section(box, "Walk", true)
	var wb := _button(walk, "Walk in first person (V)", func(): main.start_walk())
	wb.size_flags_horizontal = Control.SIZE_FILL
	_slider(walk, "Eye height", "eye_height", 1.0, 2.2, 0.05, " m")
	_slider(walk, "Walking speed (Shift runs)", "walk_speed", 0.5, 6.0, 0.1, " m/s")
	_check_setting(walk, "Floors and walls (off: fly through)", "gravity")
	_check_setting(walk, "Pass through doors and plants", "through_doors")
	_check_setting(walk, "Carry a lantern (rooms without lights)", "lantern")
	var wl := Label.new()
	wl.text = "Starts from what the middle of the view shows. Mouse looks, W A S D walk, Space jumps, V or Esc leaves."
	wl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	wl.add_theme_font_size_override("font_size", 11)
	wl.modulate = Color(0.7, 0.72, 0.76)
	walk.add_child(wl)

	# Sun
	var sun := _section(box, "Sun", true)
	_check_setting(sun, "Lapin's sun (from the file)", "use_lapin_sun")
	_slider(sun, "Direction", "sun_azimuth", 0, 360, 1, "°", true)
	_slider(sun, "Height", "sun_elevation", 0, 90, 0.5, "°", true)
	_slider(sun, "Strength", "sun_energy", 0, 8, 0.05, "")
	_slider(sun, "Colour temperature", "sun_kelvin", 1800, 9000, 50, " K")
	_check_setting(sun, "Shadows", "shadows")

	# Sky and light
	var light := _section(box, "Sky and light", false)
	_slider(light, "Exposure", "exposure", 0.2, 3.0, 0.05, "")
	_slider(light, "Sky light", "sky_energy", 0.0, 3.0, 0.05, "")
	_slider(light, "Haze", "fog", 0.0, 0.03, 0.0005, "")
	_check_setting(light, "Global illumination (SDFGI)", "gi")
	_check_setting(light, "Ambient occlusion", "ao")
	_check_setting(light, "Indirect light (SSIL)", "ssil")
	_check_setting(light, "Glow", "glow")

	# Ground
	var ground := _section(box, "Ground", false)
	_check_setting(ground, "Show the ground", "ground")
	var picker := ColorPickerButton.new()
	picker.color = main.settings.ground_color
	picker.custom_minimum_size = Vector2(0, 26)
	picker.color_changed.connect(func(c): set_setting("ground_color", c))
	ground.add_child(picker)

	# Storeys
	storey_box = _section(box, "Storeys", true)

	# The element picked
	element_box = _section(box, "Element", true)
	element_text = Label.new()
	element_text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	element_text.add_theme_font_size_override("font_size", 12)
	element_box.add_child(element_text)
	var erow := _row(element_box)
	_button(erow, "Hide", func(): main.hide_selected())
	_button(erow, "Isolate", func(): main.isolate_selected())
	_button(erow, "Show all", func(): main.show_all())

	# Quality
	var quality := _section(box, "Quality", false)
	var q := OptionButton.new()
	for n in ["Fast", "Balanced", "Best"]:
		q.add_item(n)
	q.select(int(main.settings.quality))
	q.item_selected.connect(func(i): set_setting("quality", i))
	quality.add_child(q)

	var help := Label.new()
	help.text = "Left drag orbits · right drag pans · wheel zooms · click picks · F frames · V walks · H hides this panel · P screenshot"
	help.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	help.add_theme_font_size_override("font_size", 11)
	help.modulate = Color(0.7, 0.72, 0.76)
	box.add_child(help)

	file_dialog = FileDialog.new()
	file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	file_dialog.access = FileDialog.ACCESS_FILESYSTEM
	file_dialog.use_native_dialog = true
	file_dialog.filters = PackedStringArray(["*.glb, *.gltf ; glTF models"])
	file_dialog.file_selected.connect(func(p): main.open_file(p))
	add_child(file_dialog)

	main.loaded.connect(_on_loaded)
	main.picked.connect(_on_picked)
	_on_picked({})


## The panel scaled with the window (drawn for a window 1000 pixels high, so a Retina window's doubled pixels double it),
## the 3D view left at the window's own pixels.
func _fit() -> void:
	var h := get_viewport().get_visible_rect().size.y
	scale = Vector2.ONE * max(1.0, snappedf(h / 1000.0, 0.25))
	position = Vector2(10, 10) * scale
	size = Vector2(310, (h - 20.0 * scale.y) / scale.y)


# ------------------------------------------------------------ building blocks

func _section(parent: Container, text: String, open: bool) -> VBoxContainer:
	var head := Button.new()
	head.text = ("▾ " if open else "▸ ") + text
	head.flat = true
	head.alignment = HORIZONTAL_ALIGNMENT_LEFT
	head.add_theme_font_size_override("font_size", 14)
	parent.add_child(head)
	var body := VBoxContainer.new()
	body.visible = open
	body.add_theme_constant_override("separation", 4)
	parent.add_child(body)
	head.pressed.connect(func():
		body.visible = not body.visible
		head.text = ("▾ " if body.visible else "▸ ") + text)
	return body


func _row(parent: Container) -> HBoxContainer:
	var r := HBoxContainer.new()
	parent.add_child(r)
	return r


func _button(parent: Container, text: String, action: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	b.focus_mode = Control.FOCUS_NONE
	b.pressed.connect(action)
	parent.add_child(b)
	return b


func _check(parent: Container, text: String, on: bool, action: Callable) -> CheckBox:
	var c := CheckBox.new()
	c.text = text
	c.button_pressed = on
	c.focus_mode = Control.FOCUS_NONE
	c.toggled.connect(action)
	parent.add_child(c)
	return c


func _check_setting(parent: Container, text: String, key: String) -> void:
	checks[key] = _check(parent, text, main.settings[key], func(on): set_setting(key, on))


## A slider on a setting, with its value beside its name. A sun slider moved by hand stops following Lapin's sun.
func _slider(parent: Container, text: String, key: String, lo: float, hi: float, step: float, unit: String, sun := false) -> void:
	var label := Label.new()
	label.add_theme_font_size_override("font_size", 12)
	parent.add_child(label)
	var s := HSlider.new()
	s.min_value = lo
	s.max_value = hi
	s.step = step
	s.value = main.settings[key]
	s.focus_mode = Control.FOCUS_NONE
	parent.add_child(s)
	var show := func(v: float): label.text = "%s: %s%s" % [text, _num(v, step), unit]
	show.call(s.value)
	s.value_changed.connect(func(v):
		show.call(v)
		if sun and main.settings.use_lapin_sun and absf(v - main.settings[key]) > step * 0.5:
			main.settings.use_lapin_sun = false
			checks.use_lapin_sun.set_pressed_no_signal(false)
		set_setting(key, v))
	sliders[key] = [s, show]


static func _num(v: float, step: float) -> String:
	if step >= 1.0:
		return str(int(round(v)))
	if step >= 0.01:
		return "%.2f" % v
	return "%.4f" % v


func set_setting(key: String, v: Variant) -> void:
	main.settings[key] = v
	main.apply_settings()
	main.save_settings()
	# Lapin's sun, taken again when it is turned back on, moves the direction and height sliders.
	if key == "use_lapin_sun":
		_sync_sliders()


func _sync_sliders() -> void:
	for key in sliders.keys():
		var s: HSlider = sliders[key][0]
		s.set_value_no_signal(main.settings[key])
		sliders[key][1].call(s.value)


# ------------------------------------------------------------ actions

func _open() -> void:
	if main.glb_path != "":
		file_dialog.current_dir = main.glb_path.get_base_dir()
	file_dialog.popup_centered_ratio(0.6)


func _shot() -> void:
	var path: String = await main.save_shot()
	status.text = "Screenshot saved: %s\n%s" % [path, main.info.get("status", "")]


func _camera_chosen(i: int) -> void:
	if i > 0 and i - 1 < main.cameras.size():
		main.use_camera(main.cameras[i - 1])


func _on_loaded(info: Dictionary) -> void:
	status.text = "%s\n%s" % [info.get("file", ""), info.get("status", "")]
	camera_pick.clear()
	camera_pick.add_item("Saved views: %d" % main.cameras.size() if main.cameras.size() > 0 else "No saved 3D views in the file")
	for c in main.cameras:
		camera_pick.add_item(String(c.name))
	camera_pick.disabled = main.cameras.is_empty()
	refresh_storeys()
	_sync_sliders()


func refresh_storeys() -> void:
	for c in storey_box.get_children():
		c.queue_free()
	if main.storeys.is_empty():
		var l := Label.new()
		l.text = "No storeys in the file (a flat link)."
		l.add_theme_font_size_override("font_size", 12)
		storey_box.add_child(l)
		return
	for n in main.storeys:
		var node: Node3D = n
		_check(storey_box, String(node.name), node.visible, func(on): main.set_storey_visible(node, on))


func _on_picked(d: Dictionary) -> void:
	if d.is_empty():
		element_text.text = "Click an element to see what it is."
		return
	var lines: Array[String] = [d.get("name", "")]
	for k in d.keys():
		if k != "name":
			lines.append("%s: %s" % [k, d[k]])
	element_text.text = "\n".join(lines)


## The live link's state (live.gd), under the file's.
func set_live(text: String) -> void:
	if live_label:
		live_label.text = text
		live_label.modulate = Color(0.55, 0.9, 0.6) if text.begins_with("Live") else Color(0.85, 0.8, 0.6)
