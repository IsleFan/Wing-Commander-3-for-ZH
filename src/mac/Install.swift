import Foundation
import CryptoKit

struct Problem: LocalizedError {
    let message: String
    init(_ text: String) { message = text }
    var errorDescription: String? { message }
}

let fm = FileManager.default
let folder = "WC3-ZH-1.0.0"
// Re-pin after rebuilding the Windows inventory, before the arm64 build.
let manifestHash = "e541c773e1b6c23b1c293b160a96ec5351219e8a796c0c38236ba3210397ab79"
let sourceFolder = "Master_FMVs_Source"

func digest(_ url: URL) throws -> String {
    let file = try FileHandle(forReadingFrom: url)
    defer { try? file.close() }
    var sha = SHA256()
    while let block = try file.read(upToCount: 1024 * 1024), !block.isEmpty {
        sha.update(data: block)
    }
    return sha.finalize().map { String(format: "%02x", $0) }.joined()
}

func verify(_ url: URL, _ hash: String) throws {
    guard try url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey]).isRegularFile == true,
          try url.resourceValues(forKeys: [.isSymbolicLinkKey]).isSymbolicLink != true,
          try hash == "-" || digest(url) == hash else {
        throw Problem("檔案版本不符或已修改。\n\(url.path)")
    }
}

struct Inventory {
    var game = [String: String]()
    var patch = [String: String]()
    private var films: [(input: String, hash: String, size: Int, output: String)] = []

    init(_ manifest: URL, expected: String = manifestHash) throws {
        try verify(manifest, expected)
        for line in try String(contentsOf: manifest, encoding: .utf8).split(separator: "\n") {
            let cols = line.split(separator: "\t").map(String.init)
            func safe(_ name: String) -> Bool {
                !name.hasPrefix("/") && !name.split(separator: "/").contains("..")
            }
            if cols.count == 5, cols[0] == "source", safe(cols[1]), safe(cols[4]),
               let size = Int(cols[3]), size >= 0 {
                films.append((cols[1],cols[2],size,cols[4]))
                continue
            }
            guard cols.count == 3, ["game","patch"].contains(cols[0]), safe(cols[1]) else {
                throw Problem("清單格式有誤，請重新解壓縮。")
            }
            if cols[0] == "patch" { patch[cols[1]] = cols[2] }
            else { game[cols[1]] = cols[2] }
        }
        guard game["WC3W.EXE"] != nil, game["wc3en.dll"] != nil, patch["wc3en.dll"] != nil
        else { throw Problem("清單不完整。") }
    }

    func check(_ destination: URL) throws {
        try verify(destination.appendingPathComponent("WC3W.EXE"), game["WC3W.EXE"]!)
        for (name, hash) in patch { try verify(destination.appendingPathComponent(name), hash) }
    }

    func checkFilms(_ game: URL) throws {
        let dir = game.appendingPathComponent(sourceFolder)
        guard !films.isEmpty, fm.fileExists(atPath: dir.appendingPathComponent(".wc3-zh-source-v1").path)
        else { throw Problem("找不到已驗證的原始母帶副本，請重新匯入或切回升頻版。") }
        for file in films {
            let url = dir.appendingPathComponent(file.output)
            let info = try url.resourceValues(forKeys: [.fileSizeKey,.isRegularFileKey,.isSymbolicLinkKey])
            guard info.isRegularFile == true, info.isSymbolicLink != true,
                  !file.output.hasSuffix(".mp4") || info.fileSize == file.size else {
                throw Problem("原始母帶副本不完整，請先切回升頻版。\n\(url.path)")
            }
        }
    }

    func installFilms(_ source: URL, into game: URL, progress: (Double) -> Void) throws {
        let dest = game.appendingPathComponent(sourceFolder)
        guard !films.isEmpty, !fm.fileExists(atPath: dest.path) else {
            throw Problem("清單不完整或已有原始母帶資料夾，未覆寫檔案。")
        }
        try check(game)
        let stage = game.appendingPathComponent(".source-\(UUID().uuidString)")
        try fm.createDirectory(at: stage,withIntermediateDirectories: false)
        do {
            let input = source.appendingPathComponent(sourceFolder)
            let total = films.reduce(0) { $0 + $1.size }
            var done = 0
            for (i,file) in films.enumerated() {
                let key = "Master_FMVs_Upscaled/" + file.output
                let from = patch[key] == nil ? input.appendingPathComponent(file.input) : game.appendingPathComponent(key)
                let to = stage.appendingPathComponent(file.output)
                try fm.createDirectory(at: to.deletingLastPathComponent(),withIntermediateDirectories: true)
                try fm.copyItem(at: from,to: to)
                try verify(to,patch[key] ?? file.hash)
                done += file.size
                if i % 10 == 0 { progress(Double(done)/Double(max(1,total))) }
            }
            try Data("1".utf8).write(to: stage.appendingPathComponent(".wc3-zh-source-v1"))
            try fm.moveItem(at: stage,to: dest)
            progress(1)
        } catch {
            try? fm.removeItem(at: stage)
            throw error
        }
    }

    func install(_ source: URL, patchRoot: URL, drive: URL, progress: (Double) -> Void) throws -> URL {
        let destination = drive.appendingPathComponent(folder)
        guard !fm.fileExists(atPath: destination.path),
              !drive.path.hasPrefix(source.path + "/"), source != drive else {
            throw Problem("已有中文副本或路徑重疊，未覆寫任何檔案。")
        }
        for name in ["WC3W.EXE", "wc3en.dll"] {
            try verify(source.appendingPathComponent(name), game[name]!)
        }
        for (name, hash) in patch { try verify(patchRoot.appendingPathComponent(name), hash) }
        let work = drive.appendingPathComponent(".wc3-\(UUID().uuidString)")
        try fm.createDirectory(at: work, withIntermediateDirectories: false)
        do {
            let files = game.merging(patch) { _, new in new }
            for (i, pair) in files.enumerated() {
                let (name, hash) = pair
                let from = (patch[name] == nil ? source : patchRoot).appendingPathComponent(name)
                let to = work.appendingPathComponent(name)
                try fm.createDirectory(at: to.deletingLastPathComponent(), withIntermediateDirectories: true)
                try fm.copyItem(at: from, to: to)
                try verify(to, hash)
                if name.hasSuffix(".ini") {
                    try fm.setAttributes([.posixPermissions: 0o600], ofItemAtPath: to.path)
                }
                if i % 20 == 0 { progress(Double(i) / Double(files.count)) }
            }
            for name in ["wc3w_en.ini", "wc3w_en_ingame.ini"] {
                try configure(work.appendingPathComponent(name))
            }
            let presets = work.appendingPathComponent("controllers/presets")
            let xbox = presets.appendingPathComponent("045e0b12_XboxOne_Default.joy")
            if fm.fileExists(atPath: xbox.path) {
                try fm.copyItem(at: xbox, to: presets.appendingPathComponent("045e0b13_XboxBluetooth_Default.joy"))
            }
            try check(work)
            try fm.moveItem(at: work, to: destination)
            progress(1)
            return destination
        } catch {
            try? fm.removeItem(at: work)
            throw error
        }
    }
}

// Keep the Windows comments byte-for-byte, including non-UTF8 text and CRLF.
func configure(_ file: URL) throws {
    var values = ["ENABLE_SUBTITLES":"1", "LANGUAGE_REF":"0", "WINDOWED":"1"]
    if file.lastPathComponent == "wc3w_en.ini" { values["UAC_AWARE"] = "0" }
    var data = Data()
    let original = try Data(contentsOf: file)
    for line in original.split(separator: 10, omittingEmptySubsequences: false) {
        if !data.isEmpty { data.append(10) }
        let key = String(decoding: line.prefix { $0 != 61 }, as: UTF8.self)
            .trimmingCharacters(in: .whitespaces).uppercased()
        if let value = values.removeValue(forKey: key) {
            data.append(contentsOf: "\(key)=\(value)\r".utf8)
        } else { data.append(contentsOf: line) }
    }
    guard values.isEmpty else { throw Problem("無法設定 \(file.lastPathComponent)，請先確認原版完整。") }
    try data.write(to: file, options: .atomic)
}

func bottleDrive(_ source: URL) throws -> URL {
    var path = source.resolvingSymlinksInPath()
    while path.path != "/" {
        if path.lastPathComponent == "drive_c" { return path }
        path.deleteLastPathComponent()
    }
    throw Problem("請從 CrossOver 的「Open C: Drive」找到原版 Kilrathi_Saga 資料夾。")
}

// Preserve original bytes in comments, including non-UTF8 Windows encodings.
struct Profile {
    var lines: [Data]
    init(_ data: Data) {
        lines = data.split(separator: 10, omittingEmptySubsequences: false).map { Data($0) }
    }
    var data: Data { Data(lines.joined(separator: [UInt8(10)])) }
    private func ascii(_ i: Int) -> String {
        String(decoding: lines[i].prefix { $0 != 59 }, as: UTF8.self)
            .trimmingCharacters(in: .whitespacesAndNewlines).uppercased()
    }
    private func locate(_ section: String, _ key: String) -> (key: Int?, section: Int?) {
        var header: Int?
        for i in lines.indices {
            let s = ascii(i)
            if s.hasPrefix("[") {
                if header != nil { break }
                if s == "[\(section)]" { header = i }
            } else if header != nil && s.contains("=") &&
                        s.prefix(while: { $0 != "=" }).trimmingCharacters(in: .whitespaces) == key {
                return (i,header)
            }
        }
        return (nil,header)
    }
    func read(_ section: String, _ key: String, _ fallback: Int) -> Int {
        guard let i = locate(section,key).key else { return fallback }
        return Int(ascii(i).split(separator: "=").last.map { $0.trimmingCharacters(in: .whitespaces) } ?? "") ?? fallback
    }
    mutating func set(_ section: String, _ key: String, _ value: Int) {
        let loc = locate(section,key)
        let next = Data("\(key)=\(value)\r".utf8)
        if let i = loc.key { lines[i] = next }
        else if let i = loc.section { lines.insert(next, at: i+1) }
        else { lines += [Data("[\(section)]\r".utf8),next,Data()] }
    }
}

// The five Alt+O control buttons are stored as little-endian DWORDs.
func flightDevice(_ data: Data) -> Int? {
    guard data.count == 144 else { return nil }
    let flags = data.prefix(20).indices.filter { data[$0] != 0 }
    guard flags.count == 1, let i = flags.first, i % 4 == 0, data[i] == 1 else { return nil }
    return min(i / 4, 2)
}

func selectDevice(_ data: Data, _ device: Int) throws -> Data {
    guard let current = flightDevice(data), (0...2).contains(device) else {
        throw Problem("無法辨識操控裝置設定，請在遊戲中按 Alt＋O 調整。")
    }
    if current == device { return data }
    var result = data
    result.replaceSubrange(0..<20, with: Data(count: 20))
    result[device*4] = 1
    return result
}

func saveDisc(_ data: Data) throws -> Int {
    guard data.count >= 28, data.count <= 1048576, data.starts(with: "FORM".utf8),
          data[8..<16].elementsEqual("SAVEINFO".utf8),
          data[16..<24].elementsEqual([0,0,0,8,6,0,0,0]),
          data[25..<28].elementsEqual([0,0,0]), (1...4).contains(Int(data[24]))
    else { throw Problem("無法辨認存檔的光碟編號。") }
    return Int(data[24])
}

func launchArguments(bottle: String, slot: Int?, disc: Int, mitchell: Bool, sourceMovies: Bool = false) -> [String] {
    var args = ["--bottle", bottle, "--cx-app", "C:\\\(folder)\\WC3W.EXE"]
    if mitchell { args.append("-mitchell") }
    if let n = slot { args += ["-c\(disc)", "-w\(n)"] }
    let movies = sourceMovies ? sourceFolder : "Master_FMVs_Upscaled"
    return args + ["/movies_path=\(movies)\\"]
}
