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
            ("patch", patch, ["wc3en.dll", "zh-TW/fonts/font.ttf","Master_FMVs_Upscaled/subtitles/test.en.srt"])] {
            for name in files {
                let item = dir.appendingPathComponent(name)
                try fm.createDirectory(at: item.deletingLastPathComponent(), withIntermediateDirectories: true)
                try Data((name.hasSuffix(".ini") ? ini : kind).utf8).write(to: item)
                list += "\(kind)\t\(name)\t\(try digest(item))\n"
            }
        }
        let movie = source.appendingPathComponent(sourceFolder + "/input.mp4")
        try fm.createDirectory(at: movie.deletingLastPathComponent(),withIntermediateDirectories: true)
        try Data("film".utf8).write(to: movie)
        list += "source\tinput.mp4\t\(try digest(movie))\t4\toutput.mp4\n"
        list += "source\tsubtitles/test.en.srt\t-\t5\tsubtitles/test.en.srt\n"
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
        reject { try inv.checkFilms(copy) }
        try inv.installFilms(source,into: copy) { _ in }
        try inv.checkFilms(copy)
        reject { try inv.installFilms(source,into: copy) { _ in } }
        let sub = try Data(contentsOf: copy.appendingPathComponent(sourceFolder + "/subtitles/test.en.srt"))
        precondition(sub == Data("patch".utf8))
        try Data().write(to: copy.appendingPathComponent("wc3en.dll"))
        reject { try inv.check(copy) }
        var profile = Profile(Data("[MAIN]\r\nDEAD_ZONE=3\r\n[MOUSE]\r\nDEAD_ZONE=1\r\n".utf8))
        profile.set("MOUSE","DEAD_ZONE",0)
        profile.set("WC3_ZH","TRANSIT",2)
        profile.set("WC3_ZH","RELATIVE_MOUSE",1)
        profile.set("WC3_ZH","MOUSE_SENSITIVITY",75)
        let saved = Profile(profile.data)
        var sfo = Data(count: 144)
        sfo[4] = 1
        sfo[20] = 1
        let stick = try selectDevice(sfo,2)
        precondition(flightDevice(stick) == 2 && stick[4] == 0 && stick[8] == 1 && stick[20] == 1)
        precondition(flightDevice(Data(count: 144)) == nil)
        reject { _ = try selectDevice(Data(count: 143),1) }
        precondition(saved.read("MAIN","DEAD_ZONE",9)==3 && saved.read("MOUSE","DEAD_ZONE",9)==0)
        precondition(saved.read("WC3_ZH","TRANSIT",9)==2)
        precondition(saved.read("WC3_ZH","RELATIVE_MOUSE",0)==1 &&
                     saved.read("WC3_ZH","MOUSE_SENSITIVITY",100)==75)
        var sample = Data("FORM".utf8)
        sample += Data([0,0,0,20]) + Data("SAVEINFO".utf8) + Data([0,0,0,8,6,0,0,0,4,0,0,0])
        let disc = try saveDisc(sample)
        precondition(launchArguments(bottle: "測試 Bottle", slot: 9, disc: disc, mitchell: true) ==
            ["--bottle", "測試 Bottle", "--cx-app", "C:\\WC3-ZH-1.0.0\\WC3W.EXE", "-mitchell", "-c4", "-w9", "/movies_path=Master_FMVs_Upscaled\\"])
        precondition(launchArguments(bottle: "test", slot: nil, disc: 1, mitchell: false).count == 5)
        precondition(launchArguments(bottle: "test",slot: 0,disc: 1,mitchell: true,sourceMovies: true).last ==
                     "/movies_path=Master_FMVs_Source\\")
        print("PASS: installation, rollback, settings, tamper checks, new game and save arguments")
    }
}
