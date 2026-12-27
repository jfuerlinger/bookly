import Foundation
import Security

struct Login: Codable, Equatable {
    var server: URL
    /// nil bei einem Server ohne Anmeldung, also in der lokalen Entwicklung.
    var credentials: OAuth.Credentials?
}

protocol LoginStore {
    func load() -> Login?
    func save(_ login: Login?)
}

/// Legt die Anmeldung in den Schlüsselbund, nur auf diesem Gerät und nicht im Backup lesbar.
struct KeychainLoginStore: LoginStore {
    private var item: [CFString: Any] {
        [
            kSecClass: kSecClassGenericPassword,
            kSecAttrService: "bookly",
            kSecAttrAccount: "login",
        ]
    }

    func load() -> Login? {
        var query = item
        query[kSecReturnData] = true
        var result: CFTypeRef?
        guard SecItemCopyMatching(query as CFDictionary, &result) == errSecSuccess, let data = result as? Data else {
            return nil
        }
        return try? JSONDecoder().decode(Login.self, from: data)
    }

    func save(_ login: Login?) {
        SecItemDelete(item as CFDictionary)
        guard let login, let data = try? JSONEncoder().encode(login) else { return }

        var entry = item
        entry[kSecValueData] = data
        entry[kSecAttrAccessible] = kSecAttrAccessibleWhenUnlockedThisDeviceOnly
        SecItemAdd(entry as CFDictionary, nil)
    }
}
