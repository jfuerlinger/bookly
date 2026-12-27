import CryptoKit
import ImageIO
import Observation
import UIKit

/// Lädt jedes Cover einmal und behält es am Gerät. Ein neues Cover bekommt vom Server eine neue Adresse.
@Observable
final class CoverStore {
    @ObservationIgnored private let load: (String) async throws -> Data
    @ObservationIgnored private let folder: URL
    @ObservationIgnored private let memory = NSCache<NSString, UIImage>()
    @ObservationIgnored private var running: [String: Task<UIImage?, Never>] = [:]

    init(
        load: @escaping (String) async throws -> Data,
        folder: URL = .cachesDirectory.appending(path: "covers", directoryHint: .isDirectory)
    ) {
        self.load = load
        self.folder = folder
        memory.countLimit = 200
    }

    /// Schon im Speicher, also ohne Flackern anzeigbar.
    func cached(_ path: String) -> UIImage? {
        memory.object(forKey: path as NSString)
    }

    func image(_ path: String) async -> UIImage? {
        if let image = cached(path) { return image }
        if let task = running[path] { return await task.value }

        let task = Task { await fetch(path) }
        running[path] = task
        let image = await task.value
        running[path] = nil
        return image
    }

    func clear() {
        memory.removeAllObjects()
        try? FileManager.default.removeItem(at: folder)
    }

    private func fetch(_ path: String) async -> UIImage? {
        let file = folder.appending(path: Self.fileName(for: path))
        var image = await Self.readImage(at: file)
        if image == nil, let data = try? await load(path) {
            image = await Self.storeImage(data, at: file)
        }
        if let image {
            memory.setObject(image, forKey: path as NSString)
        }
        return image
    }

    private static func fileName(for path: String) -> String {
        SHA256.hash(data: Data(path.utf8)).map { String(format: "%02x", $0) }.joined()
    }

    // Lesen und Dekodieren abseits des Hauptthreads, damit das Regal flüssig rollt

    @concurrent private nonisolated static func readImage(at file: URL) async -> UIImage? {
        (try? Data(contentsOf: file)).flatMap(decode)
    }

    @concurrent private nonisolated static func storeImage(_ data: Data, at file: URL) async -> UIImage? {
        guard let image = decode(data) else { return nil }
        try? FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        try? data.write(to: file, options: .atomic)
        return image
    }

    private nonisolated static func decode(_ data: Data) -> UIImage? {
        let options: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceShouldCacheImmediately: true,
            kCGImageSourceThumbnailMaxPixelSize: 900,
        ]
        guard let source = CGImageSourceCreateWithData(data as CFData, nil),
              let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary)
        else { return nil }
        return UIImage(cgImage: image)
    }
}
