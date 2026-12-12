import SwiftUI

/// Fortschrittsbalken mit weich animierter Füllung und Zeitmarke
/// (zeigt, wie viel des Zeitfensters schon vergangen ist).
public struct MeterBar: View {
    var value: Double       // 0…1
    var pace: Double?       // 0…1
    var color: Color
    var height: CGFloat

    public init(value: Double, pace: Double? = nil, color: Color, height: CGFloat = 8) {
        self.value = value
        self.pace = pace
        self.color = color
        self.height = height
    }

    public var body: some View {
        GeometryReader { geo in
            let w = geo.size.width
            ZStack(alignment: .leading) {
                Capsule().fill(Color.primary.opacity(0.10))
                Capsule()
                    .fill(color.gradient)
                    .frame(width: value > 0 ? max(height, w * min(max(value, 0), 1)) : 0)
                if let pace {
                    RoundedRectangle(cornerRadius: 1)
                        .fill(Color.primary.opacity(0.55))
                        .frame(width: 2, height: height + 6)
                        .offset(x: max(0, min(w - 2, w * pace - 1)))
                }
            }
        }
        .frame(height: height)
        .animation(.spring(response: 0.6, dampingFraction: 0.85), value: value)
        .animation(.easeInOut(duration: 0.4), value: color)
        .accessibilityElement()
        .accessibilityValue(Text("\(Int((value * 100).rounded())) %"))
    }
}

/// Ringanzeige (für Widget und iPhone).
public struct RingGauge: View {
    var value: Double
    var color: Color
    var lineWidth: CGFloat

    public init(value: Double, color: Color, lineWidth: CGFloat = 10) {
        self.value = value
        self.color = color
        self.lineWidth = lineWidth
    }

    public var body: some View {
        ZStack {
            Circle().stroke(Color.primary.opacity(0.10), lineWidth: lineWidth)
            Circle()
                .trim(from: 0, to: min(max(value, 0.001), 1))
                .stroke(color.gradient, style: StrokeStyle(lineWidth: lineWidth, lineCap: .round))
                .rotationEffect(.degrees(-90))
        }
        .animation(.spring(response: 0.7, dampingFraction: 0.85), value: value)
    }
}

/// Zwei ineinanderliegende Ringe: außen 5 Stunden, innen Woche.
public struct DoubleRing: View {
    var outer: Double
    var inner: Double
    var outerColor: Color
    var innerColor: Color
    var lineWidth: CGFloat

    public init(outer: Double, inner: Double, outerColor: Color, innerColor: Color, lineWidth: CGFloat = 9) {
        self.outer = outer
        self.inner = inner
        self.outerColor = outerColor
        self.innerColor = innerColor
        self.lineWidth = lineWidth
    }

    public var body: some View {
        ZStack {
            RingGauge(value: outer, color: outerColor, lineWidth: lineWidth)
            RingGauge(value: inner, color: innerColor, lineWidth: lineWidth)
                .padding(lineWidth * 1.45)
        }
    }
}
