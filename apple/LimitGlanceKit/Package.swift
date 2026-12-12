// swift-tools-version: 5.9
import PackageDescription

// Gemeinsame Logik und Oberflächenbausteine für die Mac-App, die iPhone-App und das Widget.
let package = Package(
    name: "LimitGlanceKit",
    defaultLocalization: "de",
    platforms: [
        .macOS(.v13),
        .iOS(.v17),
    ],
    products: [
        .library(name: "LimitGlanceKit", targets: ["LimitGlanceKit"]),
    ],
    targets: [
        .target(name: "LimitGlanceKit"),
        .testTarget(name: "LimitGlanceKitTests", dependencies: ["LimitGlanceKit"]),
    ]
)
