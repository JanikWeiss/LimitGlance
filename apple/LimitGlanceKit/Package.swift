// swift-tools-version: 5.9
import PackageDescription

// Logik und Oberflächenbausteine der Mac-App.
let package = Package(
    name: "LimitGlanceKit",
    defaultLocalization: "de",
    platforms: [
        .macOS(.v13),
    ],
    products: [
        .library(name: "LimitGlanceKit", targets: ["LimitGlanceKit"]),
    ],
    targets: [
        .target(name: "LimitGlanceKit"),
        .testTarget(name: "LimitGlanceKitTests", dependencies: ["LimitGlanceKit"]),
    ]
)
