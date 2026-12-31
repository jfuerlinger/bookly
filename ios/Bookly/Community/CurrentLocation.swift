import CoreLocation

/// Fragt den Standort des Geräts einmal ab.
enum CurrentLocation {
    static func find() async throws -> Profile.Location {
        let session = CLServiceSession(authorization: .whenInUse)
        defer { session.invalidate() }

        for try await update in CLLocationUpdate.liveUpdates() {
            if update.authorizationDenied || update.authorizationDeniedGlobally || update.authorizationRestricted {
                throw LibraryError(
                    kind: .rejected,
                    message: "\(AppInfo.name) darf deinen Standort nicht verwenden. Erlaube es in den Einstellungen oder such nach deinem Ort.")
            }
            if let coordinate = update.location?.coordinate {
                return Profile.Location(latitude: coordinate.latitude, longitude: coordinate.longitude)
            }
            if update.locationUnavailable { break }
        }
        try Task.checkCancellation()
        throw LibraryError(kind: .rejected, message: "Der Standort ließ sich nicht ermitteln. Such stattdessen nach deinem Ort.")
    }
}
