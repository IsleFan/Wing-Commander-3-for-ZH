import Foundation
import CryptoKit

struct Problem: LocalizedError {
    let message: String
    init(_ text: String) { message = text }
    var errorDescription: String? { message }
}

let fm = FileManager.default
let folder = "WC3-ZH-Beta-1"
// Bind this helper to the reviewed Windows Beta 1 inventory, including the patch.
let manifestHash = "702baffec1aa9aa1bab8d837aed9cbf21746928fa8fc6928c377c41a916b6990"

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

    init(_ manifest: URL, expected: String = manifestHash) throws {
        try verify(manifest, expected)
        for line in try String(contentsOf: manifest, encoding: .utf8).split(separator: "\n") {
            let cols = line.split(separator: "\t").map(String.init)
            guard cols.count == 3, ["game","patch"].contains(cols[0]),
                  !cols[1].hasPrefix("/"), !cols[1].split(separator: "/").contains("..") else {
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

func launchArguments(bottle: String, slot: Int?) -> [String] {
    var args = ["--bottle", bottle, "--cx-app", "C:\\\(folder)\\WC3W.EXE"]
    if let n = slot { args.append("-w\(n)") }
    return args + ["/movies_path=Master_FMVs_Upscaled\\"]
}
