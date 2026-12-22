import Foundation

public struct SharedAppGroup {
    public static var appGroupId: String {
        Bundle.main.object(forInfoDictionaryKey: "LifeosAppGroupIdentifier") as? String ?? ""
    }
    public static let widgetSnapshotFileName = "widget_snapshot.json"

    private static func fileURL(_ name: String) throws -> URL {
        guard !appGroupId.isEmpty,
              let container = FileManager.default.containerURL(forSecurityApplicationGroupIdentifier: appGroupId) else {
            throw NSError(domain: "SharedAppGroup", code: 1,
                          userInfo: [NSLocalizedDescriptionKey: "App Group container not available (\(appGroupId))"])
        }
        return container.appendingPathComponent(name)
    }

    private static func coordinate<T>(url: URL, writing: Bool, block: (URL) throws -> T) throws -> T {
        let coordinator = NSFileCoordinator(filePresenter: nil)
        var error: NSError?
        var result: Result<T, Error>?
        let accessor: (URL) -> Void = { target in
            result = Result { try block(target) }
        }
        if writing {
            coordinator.coordinate(writingItemAt: url, options: [], error: &error, byAccessor: accessor)
        } else {
            coordinator.coordinate(readingItemAt: url, options: [], error: &error, byAccessor: accessor)
        }
        if let error = error { throw error }
        guard let result = result else {
            throw NSError(domain: "SharedAppGroup", code: 2, userInfo: [NSLocalizedDescriptionKey: "File coordination failed"])
        }
        return try result.get()
    }

    public static func loadWidgetSnapshot() -> WidgetSnapshotDTO? {
        do {
            let url = try fileURL(widgetSnapshotFileName)
            return try coordinate(url: url, writing: false) { target in
                guard FileManager.default.fileExists(atPath: target.path) else { return nil }
                return try JSONDecoder().decode(WidgetSnapshotDTO.self, from: Data(contentsOf: target))
            }
        } catch {
            NSLog("LifeOS widget snapshot: %@", error.localizedDescription)
            return nil
        }
    }

    public static func saveWidgetSnapshot(data: Data) throws {
        let snapshot = try JSONDecoder().decode(WidgetSnapshotDTO.self, from: data)
        guard snapshot.version == 1, !snapshot.userId.isEmpty, !snapshot.householdId.isEmpty else {
            throw NSError(domain: "SharedAppGroup", code: 3, userInfo: [NSLocalizedDescriptionKey: "Invalid widget identity/version"])
        }
        try coordinate(url: fileURL(widgetSnapshotFileName), writing: true) {
            try data.write(to: $0, options: [.atomic])
        }
    }

    private static func clearFile(_ name: String) throws {
        try coordinate(url: fileURL(name), writing: true) {
            if FileManager.default.fileExists(atPath: $0.path) { try FileManager.default.removeItem(at: $0) }
        }
    }

    public static func clearWidgetSnapshot() throws { try clearFile(widgetSnapshotFileName) }
}

public struct WidgetSnapshotDTO: Codable {
    public let version: Int
    public let householdId: String
    public let userId: String
    public let generatedAt: String
    public let timeZoneId: String
    public let events: [WidgetEventItemDTO]
}

public struct WidgetEventItemDTO: Codable, Identifiable {
    public let id: String
    public let kind: String
    public let title: String
    public let date: String
    public let startMinute: Int?
    public let endMinute: Int?
    public let startIso: String?
    public let subtitle: String?
    public let deepLink: String
    public var eventType: String { kind }
    public var eventDate: String { date }
    public var isoString: String? { startIso }
}
