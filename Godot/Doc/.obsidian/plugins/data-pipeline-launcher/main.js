/* 通用按钮启动器：侧边栏按钮可配置（设置 → 插件选项），支持
 *   - 自定义命令（手动输入程序 + 参数）
 *   - 脚本文件：bat / python（uv run 或 python）/ powershell
 * 配置存插件 data.json；脚本/工作目录路径支持库根相对（跨机器通用）或绝对；
 * 每次运行输出落盘插件目录 logs/<按钮id>.log（避免管道写满卡死，便于排查）。
 * 注意：Obsidian 插件内 __dirname 指向 Obsidian 安装目录（非插件目录），
 * 一切路径用 vault.adapter.getBasePath() 从库根拼接。 */
const { Plugin, PluginSettingTab, Setting, Notice, setIcon } = require("obsidian");
const { spawn } = require("child_process");
const fs = require("fs");
const path = require("path");

const TYPES = {
  script_bat: { name: "bat 脚本", toCmd: (cfg, p) => ["cmd.exe", ["/c", p]] },
  script_py: {
    name: "python 脚本",
    toCmd: (cfg, p) => (cfg.runner === "python" ? ["python", [p]] : ["uv", ["run", p]]),
  },
  script_ps: { name: "powershell 脚本", toCmd: (cfg, p) => ["powershell", ["-ExecutionPolicy", "Bypass", "-File", p]] },
  custom: { name: "自定义命令" },
};

// 空格分隔、双/单引号分组的参数解析
function parseArgs(text) {
  const out = [];
  const re = /"([^"]*)"|'([^']*)'|(\S+)/g;
  let m;
  while ((m = re.exec(text || ""))) out.push(m[1] ?? m[2] ?? m[3]);
  return out;
}

const DEFAULTS = {
  buttons: [
    { id: "start", name: "启动数据管线服务器", icon: "play", type: "script_py", runner: "uv", path: "GameData/tools/Program/server.py", cwd: "" },
    { id: "stop", name: "停止数据管线服务器", icon: "square", type: "custom", program: "curl", args: "-s --noproxy * -X POST http://127.0.0.1:8712/shutdown", cwd: "" },
  ],
};

class LauncherSettingTab extends PluginSettingTab {
  constructor(app, plugin) {
    super(app, plugin);
    this.plugin = plugin;
  }
  display() {
    const { containerEl } = this;
    containerEl.empty();
    containerEl.createEl("h2", { text: "通用按钮启动器" });
    new Setting(containerEl)
      .setName("说明")
      .setDesc("侧边栏按钮即时生效；命令面板入口重载插件后更新。脚本/工作目录路径相对库根（也可绝对路径）；运行日志在本插件目录 logs/ 下。");
    this.plugin.cfg.buttons.forEach((b, i) => this.renderButton(containerEl, b, i));
    new Setting(containerEl).addButton((btn) =>
      btn.setButtonText("添加按钮").setCta().onClick(async () => {
        this.plugin.cfg.buttons.push({
          id: "btn" + (this.plugin.cfg.buttons.length + 1),
          name: "新按钮", icon: "terminal", type: "custom",
          program: "", args: "", path: "", runner: "uv", cwd: "",
        });
        await this.plugin.saveAll();
        this.display();
      }));
  }
  renderButton(containerEl, b, i) {
    const upd = async () => { await this.plugin.saveAll(); this.plugin.refreshRibbon(); };
    const box = containerEl.createDiv();
    box.style.border = "1px solid var(--background-modifier-border)";
    box.style.borderRadius = "8px";
    box.style.padding = "8px 12px";
    box.style.margin = "10px 0";

    new Setting(box).setName("按钮 " + (i + 1)).addExtraButton((x) =>
      x.setIcon("trash-2").setTooltip("删除此按钮").onClick(async () => {
        this.plugin.cfg.buttons.splice(i, 1);
        await upd();
        this.display();
      }));

    new Setting(box).setName("名称").addText((t) =>
      t.setValue(b.name).onChange(async (v) => { b.name = v; await upd(); }));

    const iconSetting = new Setting(box)
      .setName("图标")
      .setDesc("lucide 图标名，如 play / square / terminal / settings / zap / rocket / file-code");
    const preview = iconSetting.nameEl.createEl("span", { text: " " });
    const drawPreview = (v) => { try { setIcon(preview, v || "terminal"); } catch (e) { /* 未知图标名不影响配置 */ } };
    drawPreview(b.icon);
    iconSetting.addText((t) => t.setValue(b.icon).onChange(async (v) => { b.icon = v; drawPreview(v); await upd(); }));

    new Setting(box).setName("执行方式").addDropdown((d) => {
      d.addOptions(Object.fromEntries(Object.entries(TYPES).map(([k, v]) => [k, v.name])));
      d.setValue(b.type || "custom");
      d.onChange(async (v) => { b.type = v; await upd(); this.display(); });
    });

    if (b.type === "custom") {
      new Setting(box).setName("程序").setDesc("如 uv / python / curl / cmd").addText((t) =>
        t.setValue(b.program).onChange(async (v) => { b.program = v; await upd(); }));
      new Setting(box).setName("参数").setDesc("空格分隔，引号可分组，如 -s --noproxy * -X POST http://…").addText((t) =>
        t.setValue(b.args).onChange(async (v) => { b.args = v; await upd(); }));
    } else {
      new Setting(box).setName("脚本路径").setDesc("库根相对（如 GameData/tools/Program/server.py）或绝对路径").addText((t) =>
        t.setValue(b.path).onChange(async (v) => { b.path = v; await upd(); }));
      if (b.type === "script_py") {
        new Setting(box).setName("运行器").addDropdown((d) => {
          d.addOptions({ uv: "uv run（推荐）", python: "python" });
          d.setValue(b.runner || "uv");
          d.onChange(async (v) => { b.runner = v; await upd(); });
        });
      }
    }

    new Setting(box).setName("工作目录").setDesc("留空 = 库根；库根相对或绝对路径").addText((t) =>
      t.setValue(b.cwd).onChange(async (v) => { b.cwd = v; await upd(); }));
  }
}

module.exports = class extends Plugin {
  async onload() {
    this.cfg = Object.assign({}, DEFAULTS, await this.loadData());
    if (!Array.isArray(this.cfg.buttons) || !this.cfg.buttons.length) this.cfg.buttons = DEFAULTS.buttons;
    this.addSettingTab(new LauncherSettingTab(this.app, this));
    this.refreshRibbon();
  }
  basePath() {
    return this.app.vault.adapter.getBasePath();
  }
  pluginDir() {
    return path.join(this.basePath(), this.manifest.dir);
  }
  resolve(p) {
    return p && path.isAbsolute(p) ? p : path.join(this.basePath(), p || "");
  }
  async saveAll() {
    await this.saveData(this.cfg);
  }
  refreshRibbon() {
    (this.ribbonEls || []).forEach((el) => el.remove());
    this.ribbonEls = [];
    for (const b of this.cfg.buttons) {
      if (!b.name) continue;
      this.ribbonEls.push(this.addRibbonIcon(b.icon || "terminal", b.name, () => this.run(b)));
    }
    // 命令面板入口按 id 只注册一次（Obsidian 无移除命令 API；改动后重载插件生效）
    if (!this.cmdsRegistered) {
      for (const b of this.cfg.buttons) {
        if (!b.id || !b.name) continue;
        this.addCommand({ id: b.id, name: "运行：" + b.name, callback: () => this.run(b) });
      }
      this.cmdsRegistered = true;
    }
  }
  run(b) {
    let cmd, args;
    if (b.type === "custom" || !TYPES[b.type] || !TYPES[b.type].toCmd) {
      cmd = b.program;
      args = parseArgs(b.args);
      if (!cmd) { new Notice("「" + b.name + "」未配置程序"); return; }
    } else {
      const script = this.resolve(b.path);
      if (!fs.existsSync(script)) { new Notice("「" + b.name + "」脚本不存在: " + script); return; }
      [cmd, args] = TYPES[b.type].toCmd(b, script);
    }
    const logDir = path.join(this.pluginDir(), "logs");
    try { fs.mkdirSync(logDir, { recursive: true }); } catch (e) { /* 已存在或无权限 */ }
    const out = fs.openSync(path.join(logDir, (b.id || "btn") + ".log"), "a");
    try {
      const child = spawn(cmd, args, {
        cwd: this.resolve(b.cwd || ""),
        shell: false,
        detached: false,
        windowsHide: true,
        stdio: ["ignore", out, out],
      });
      child.on("error", (e) => new Notice("「" + b.name + "」启动失败: " + e.message));
      child.on("exit", (code) => {
        if (code === 0) new Notice("「" + b.name + "」完成（退出码 0）");
        else new Notice("「" + b.name + "」异常退出: code=" + code + "（见 logs/" + (b.id || "btn") + ".log）");
      });
      new Notice("「" + b.name + "」已启动");
    } catch (e) {
      new Notice("「" + b.name + "」启动异常: " + e.message);
    }
  }
};
