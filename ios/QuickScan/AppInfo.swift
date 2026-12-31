import Foundation

/// Angaben, die der Build festlegt, siehe Config/Bookly.xcconfig.
nonisolated enum AppInfo {
    /// Der Name am Startbildschirm.
    static let name = text("CFBundleDisplayName") ?? "Bookly"
    /// Vorgegebener Server, nil in einem Build ohne feste Adresse.
    static let server = text("BooklyServer")

    private static func text(_ key: String) -> String? {
        let value = Bundle.main.object(forInfoDictionaryKey: key) as? String
        return value?.isEmpty == false ? value : nil
    }
}
