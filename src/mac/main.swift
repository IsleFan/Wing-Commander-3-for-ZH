import AppKit

func ask(_ title: String, _ info: String, _ buttons: [String]) -> Int {
    let alert = NSAlert()
    alert.messageText = title
    alert.informativeText = info
    for name in buttons { alert.addButton(withTitle: name) }
    return alert.runModal().rawValue - NSApplication.ModalResponse.alertFirstButtonReturn.rawValue
}

func choose(_ title: String, at start: URL, directory: Bool = true) -> URL? {
    let panel = NSOpenPanel()
    panel.message = title
    panel.canChooseDirectories = directory
    panel.canChooseFiles = !directory
    panel.canCreateDirectories = false
    panel.directoryURL = start
    return panel.runModal() == .OK ? panel.url : nil
}

func run() throws {
    let wine = "Contents/SharedSupport/CrossOver/bin/wine"
    let homes = [URL(fileURLWithPath: "/Applications"), fm.homeDirectoryForCurrentUser.appendingPathComponent("Applications")]
    guard let runner = homes.map({ $0.appendingPathComponent("CrossOver.app/" + wine) })
        .first(where: { fm.isExecutableFile(atPath: $0.path) }) else {
        throw Problem("找不到 CrossOver.app。請先在「應用程式」安裝 CrossOver，並在容器內試跑 Windows 30 週年版原作。")
    }
    var kit = Bundle.main.bundleURL.deletingLastPathComponent()
    if !fm.fileExists(atPath: kit.appendingPathComponent("Files.tsv").path) {
        guard let selected = choose("請選擇解壓縮後含 Files.tsv 和 Patch 的資料夾", at: fm.homeDirectoryForCurrentUser) else { return }
        kit = selected
    }
    let inventory = try Inventory(kit.appendingPathComponent("Files.tsv"))
    let bottles = fm.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/CrossOver/Bottles")
    let prefs = UserDefaults.standard
    let last = prefs.url(forKey: "original")
    guard var source = choose("請選擇 CrossOver 容器中的原版 Kilrathi_Saga 資料夾",
                              at: last?.deletingLastPathComponent() ?? bottles) else { return }
    if fm.fileExists(atPath: source.appendingPathComponent("Kilrathi_Saga/WC3W.EXE").path) {
        source = source.appendingPathComponent("Kilrathi_Saga")
    }
    let drive = try bottleDrive(source)
    let bottle = drive.deletingLastPathComponent().lastPathComponent
    let game = drive.appendingPathComponent(folder)
    if !fm.fileExists(atPath: game.path) {
        guard ask("建立《銀河飛將 3》中文副本？",
                  "容器「\(bottle)」\n\(game.path)\n\n請預留 8 GB。原版與原有存檔會保留在原處。本測試版不會匯入舊存檔。",
                  ["建立副本","取消"]) == 0 else { return }
        let wait = NSAlert()
        wait.messageText = "正在核對並複製遊戲"
        wait.informativeText = "請稍候，首次安裝可能需要幾分鐘。"
        let bar = NSProgressIndicator(frame: NSRect(x: 0, y: 0, width: 300, height: 14))
        bar.isIndeterminate = false
        bar.maxValue = 1
        wait.accessoryView = bar
        wait.layout()
        wait.window.center()
        wait.window.makeKeyAndOrderFront(nil)
        defer { wait.window.orderOut(nil) }
        _ = try inventory.install(source, patchRoot: kit.appendingPathComponent("Patch"), drive: drive) {
            bar.doubleValue = $0
            wait.window.displayIfNeeded()
            _ = RunLoop.current.run(mode: .default, before: Date(timeIntervalSinceNow: 0.002))
        }
    } else {
        try inventory.check(game)
    }
    prefs.set(source, forKey: "original")
    let action = ask("《銀河飛將 3》正體中文 Beta 1",
                     "CrossOver 容器「\(bottle)」\n請先關閉原版遊戲。若啟動失敗，可從同一容器的 Run Command 手動啟動。",
                     ["開始新遊戲","讀取存檔","開啟副本","取消"])
    var slot: Int?
    switch action {
    case 0: break
    case 1:
        guard let save = choose("選擇 00000000.WSG 至 00000099.WSG 的手動存檔", at: game, directory: false) else { return }
        let name = save.lastPathComponent.uppercased()
        guard save.deletingLastPathComponent().resolvingSymlinksInPath().path == game.resolvingSymlinksInPath().path,
              name.range(of: #"^000000[0-9]{2}\.WSG$"#, options: .regularExpression) != nil,
              let number = Int(name.prefix(8)), let size = try save.resourceValues(forKeys: [.fileSizeKey]).fileSize,
              size > 28, size <= 1048576, try Data(contentsOf: save).starts(with: "FORM".utf8)
        else { throw Problem("請選擇中文副本中的手動存檔，略過 WSG_NDX.WSG 和任務暫存。") }
        slot = number
    case 2: NSWorkspace.shared.open(game); return
    default: return
    }
    let process = Process()
    process.executableURL = runner
    process.currentDirectoryURL = game
    process.arguments = launchArguments(bottle: bottle, slot: slot)
    try process.run()
    for _ in 0..<20 where process.isRunning { Thread.sleep(forTimeInterval: 0.1) }
    if !process.isRunning && process.terminationStatus != 0 {
        throw Problem("CrossOver 回傳 \(process.terminationStatus)。請依 README.txt 的手動啟動方式測試。")
    }
}

let app = NSApplication.shared
app.setActivationPolicy(.regular)
app.activate(ignoringOtherApps: true)
do { try run() }
catch { _ = ask("無法完成操作", error.localizedDescription, ["關閉"]) }
