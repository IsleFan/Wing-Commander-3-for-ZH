import Foundation

@main
struct Test {
    static func reject(_ action: () throws -> Void) {
        do { try action(); fatalError("Unexpected success") } catch {}
    }
    static func main() throws {
        let base = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try fm.createDirectory(at: base, withIntermediateDirectories: false)
        defer { try? fm.removeItem(at: base) }
        let drive = base.appendingPathComponent("測試 Bottle/drive_c")
        let source = drive.appendingPathComponent("Games/Wing Commander III/Kilrathi_Saga")
        let patch = base.appendingPathComponent("Patch")
        let manifest = base.appendingPathComponent("Files.tsv")
        let ini = "[MAIN]\r\nUAC_AWARE=2\r\nWINDOWED=0\r\nENABLE_SUBTITLES=0\r\nLANGUAGE_REF=2\r\n"
        var list = ""
        for (kind, dir, files) in [
            ("game", source, ["WC3W.EXE", "wc3en.dll", "wc3w_en.ini", "wc3w_en_ingame.ini", "Data/test.iff"]),
            ("patch", patch, ["wc3en.dll", "zh-TW/fonts/font.ttf"])] {
            for name in files {
                let item = dir.appendingPathComponent(name)
                try fm.createDirectory(at: item.deletingLastPathComponent(), withIntermediateDirectories: true)
                try Data((name.hasSuffix(".ini") ? ini : kind).utf8).write(to: item)
                list += "\(kind)\t\(name)\t\(try digest(item))\n"
            }
        }
        try Data(list.utf8).write(to: manifest)
        reject { _ = try Inventory(manifest) }
        let inv = try Inventory(manifest, expected: digest(manifest))
        let actualDrive = try bottleDrive(source)
        precondition(actualDrive.path == drive.resolvingSymlinksInPath().path)
        func install() throws -> URL { try inv.install(source, patchRoot: patch, drive: drive) { _ in } }
        let asset = source.appendingPathComponent("Data/test.iff")
        try Data("bad".utf8).write(to: asset)
        reject { _ = try install() }
        let contents = try fm.contentsOfDirectory(atPath: drive.path)
        precondition(contents == ["Games"])
        try Data("game".utf8).write(to: asset)
        let copy = try install()
        reject { _ = try install() }
        let config = try String(contentsOf: copy.appendingPathComponent("wc3w_en.ini"), encoding: .utf8)
        precondition(config == "[MAIN]\r\nUAC_AWARE=0\r\nWINDOWED=1\r\nENABLE_SUBTITLES=1\r\nLANGUAGE_REF=0\r\n")
        let original = try String(contentsOf: source.appendingPathComponent("wc3w_en.ini"), encoding: .utf8)
        precondition(original == ini)
        try inv.check(copy)
        try Data().write(to: copy.appendingPathComponent("wc3en.dll"))
        reject { try inv.check(copy) }
        precondition(launchArguments(bottle: "測試 Bottle", slot: 9) ==
            ["--bottle", "測試 Bottle", "--cx-app", "C:\\WC3-ZH-Beta-1\\WC3W.EXE", "-w9", "/movies_path=Master_FMVs_Upscaled\\"])
        precondition(launchArguments(bottle: "test", slot: nil).count == 5)
        print("PASS: installation, rollback, settings, tamper checks, new game and save arguments")
    }
}
