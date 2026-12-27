/// Prüft gescannte Strichcodes. Eingetippte Nummern prüft der Server, er kennt auch die alte ISBN-10.
enum ISBN {
    static func fromBarcode(_ payload: String?) -> String? {
        guard let payload, payload.count == 13, payload.hasPrefix("978") || payload.hasPrefix("979") else { return nil }

        let digits = payload.compactMap { $0.isASCII ? $0.wholeNumberValue : nil }
        guard digits.count == 13 else { return nil }

        let sum = digits.enumerated().reduce(0) { $0 + $1.element * ($1.offset.isMultiple(of: 2) ? 1 : 3) }
        return sum.isMultiple(of: 10) ? payload : nil
    }
}
