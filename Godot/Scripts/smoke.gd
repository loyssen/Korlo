extends SceneTree
## 无头门禁使用固定测试视口，避免默认 64×64 导致鱼在自跑开火前出界。

func _initialize():
	call_deferred("start_demo")

func start_demo():
	root.size = Vector2i(1152, 648)
	var result = change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene"))
	if result != OK:
		push_error("无法加载冒烟主场景：%s" % result)
		quit(1)
