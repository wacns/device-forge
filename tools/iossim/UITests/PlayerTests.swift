import XCTest

/// Plays the installed game like a person: every touch goes through iOS to the app. Where to touch comes from probe.json, which
/// the app writes in this mode (Client/TouchProbe.cs). Results: OUT/touch_report.txt and OUT/*.png.
final class PlayerTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "com.wacns.deviceforge")
    private var out = "", probePath = ""
    private var report: [String] = []
    private var shots = 0

    private struct Spot { let n: String; let x, y, w, h: Double }

    private func say(_ s: String) {
        report.append(s)
        print("[Player] " + s)
        try? (report.joined(separator: "\n") + "\n").write(toFile: out + "/touch_report.txt", atomically: true, encoding: .utf8)
    }

    private func probe() -> [String: Any] {
        for _ in 0..<20 {
            if let d = FileManager.default.contents(atPath: probePath), let o = try? JSONSerialization.jsonObject(with: d) as? [String: Any] { return o }
            usleep(100_000)
        }
        return [:]
    }

    private func spots(_ p: [String: Any], _ key: String) -> [Spot] {
        ((p[key] as? [[String: Any]]) ?? []).map { Spot(n: $0["n"] as? String ?? "", x: $0["x"] as? Double ?? 0, y: $0["y"] as? Double ?? 0, w: $0["w"] as? Double ?? 0, h: $0["h"] as? Double ?? 0) }
    }

    private func at(_ x: Double, _ y: Double) -> XCUICoordinate { app.coordinate(withNormalizedOffset: CGVector(dx: x, dy: y)) }

    private func shot(_ name: String) {
        shots += 1
        let file = String(format: "%@/touch_%02d_%@.png", out, shots, name)
        try? XCUIScreen.main.screenshot().pngRepresentation.write(to: URL(fileURLWithPath: file))
    }

    private func num(_ p: [String: Any], _ k: String) -> Int { p[k] as? Int ?? Int(p[k] as? Double ?? -1) }
    private func alive(_ what: String) -> Bool {
        if app.state == .runningForeground { return true }
        say("FAIL the app is not running after " + what + " (state \(app.state.rawValue))")
        return false
    }

    func testPlay() throws {
        continueAfterFailure = true
        let env = ProcessInfo.processInfo.environment
        out = env["SIM_OUT"] ?? NSTemporaryDirectory()
        probePath = (env["SIM_DATA"] ?? "") + "/Documents/probe.json"
        XCUIDevice.shared.orientation = .landscapeLeft
        app.launchEnvironment = ["DEVICEFORGE_PROBE": "1"]
        app.launch()
        var p = probe()
        let bootEnd = Date().addingTimeInterval(60)
        while p.isEmpty && Date() < bootEnd { sleep(1); p = probe() }
        say("app frame \(app.frame), probe layout: \(p["layout"] ?? "none"), orientation \(p["orientation"] ?? "")")
        if p.isEmpty { say("FAIL no probe.json: the app did not start its first screen"); shot("no_probe"); XCTFail("no probe"); return }

        playLesson()
        tour()
        lifecycle()
        let failed = report.filter { $0.hasPrefix("FAIL") }
        XCTAssertTrue(failed.isEmpty, failed.joined(separator: "\n"))
    }

    private func playLesson() {
        var step = "", tries = 0
        var since = Date(), restSince: Date? = nil, rests = 0
        for _ in 0..<60 where probe()["lesson"] as? Bool != true { sleep(1) }   // it begins a moment after the first screen
        if probe()["lesson"] as? Bool != true { say("FAIL the lesson did not start"); shot("no_lesson"); return }
        let end = Date().addingTimeInterval(12 * 60)
        while Date() < end {
            guard alive("step " + step) else { return }
            let p = probe()
            guard p["lesson"] as? Bool == true else { say("PASS lesson over, week \(num(p, "week"))"); return }
            let now = p["step"] as? String ?? ""
            if now != step {
                if !step.isEmpty { say("PASS step \(step) done after \(tries) touches") }
                step = now; tries = 0; rests = 0; since = Date(); restSince = nil
                if !step.isEmpty { usleep(900_000); shot("step_" + step) }
                continue
            }
            if step == "done" { usleep(500_000); say("PASS lesson reached its last step"); return }
            if p["resting"] as? Bool == true {
                if restSince == nil { restSince = Date() }
                if Date().timeIntervalSince(restSince!) > 6 {
                    let press = spots(p, "primary").last ?? spots(p, "named").first { $0.n == "setpiece-skip" }
                    say("info between steps (\(step)): pressing \(press?.n ?? "the middle")")
                    at(press?.x ?? 0.5, press?.y ?? 0.5).tap()
                    restSince = Date(); rests += 1
                    if rests > 15 { say("FAIL step \(step): something stays open over the lesson"); shot("covered_" + step); break }
                }
                usleep(300_000); continue
            }
            restSince = nil
            let targets = spots(p, "targets")
            if p["showing"] as? Bool != true || p["waits"] as? Bool == true || targets.isEmpty {
                if Date().timeIntervalSince(since) > 60 { say("FAIL step \(step): nothing to touch for 60 s"); shot("stuck_" + step); break }
                usleep(300_000); continue
            }
            tries += 1
            let t = targets[0], before = num(p, "downs")
            if p["drag"] as? Bool == true && targets.count > 1 && tries <= 3 {
                at(t.x, t.y).press(forDuration: 0.1, thenDragTo: at(targets[1].x, targets[1].y), withVelocity: 250, thenHoldForDuration: 0.2)
            } else { at(t.x, t.y).tap() }
            sleep(1)
            let q = probe()
            if num(q, "downs") <= before { say("FAIL step \(step): touch \(tries) on \(t.n) never reached the game") }
            if q["step"] as? String == step {
                say("info step \(step): touch \(tries) on \(t.n) (\(t.x),\(t.y)), last event: \(q["last"] ?? "")")
                if p["drag"] as? Bool == true && tries == 3 { say("FAIL step \(step): three drags did not place it; tapping instead"); shot("drag_failed_" + step) }
                if tries >= 9 { say("FAIL step \(step): nine touches changed nothing"); shot("stuck_" + step); break }
            }
        }
        if let s = spots(probe(), "named").first(where: { $0.n == "lesson-skip" }) {
            at(s.x, s.y).tap(); sleep(2); shot("skip_asked")
            if let go = spots(probe(), "named").first(where: { $0.n == "lesson-go" }) { at(go.x, go.y).tap(); sleep(3) }
            if probe()["lesson"] as? Bool == true { say("FAIL Skip did not end the lesson") }
            shot("skipped")
            if let x = spots(probe(), "named").first(where: { $0.n == "sheet-close" }) { at(x.x, x.y).tap(); sleep(2) }
            say("info lesson left with Skip")
        }
    }

    private func clearCards() {
        for _ in 0..<3 {
            let p = probe()
            guard p["modal"] as? Bool == true, let ok = spots(p, "named").first(where: { $0.n == "intro-ok" }) ?? spots(p, "named").first(where: { $0.n == "sheet-close" }) ?? spots(p, "primary").last else { return }
            say("info closing \(ok.n)")
            at(ok.x, ok.y).tap(); sleep(2)
        }
    }

    private func tour() {
        if probe()["lesson"] as? Bool == true { sleep(3) }
        for id in ["Home", "Bench", "Research", "Market", "Products", "Offers", "Company", "Finance"] {
            guard alive("the tour before " + id) else { return }
            clearCards()
            guard let r = spots(probe(), "named").first(where: { $0.n == "rail-" + id }) else { say("FAIL tour: no rail button for \(id)"); shot("tour_no_" + id); continue }
            at(r.x, r.y).tap(); sleep(2)
            let p = probe()
            say((p["screen"] as? String == id ? "PASS" : "FAIL") + " tour: rail \(id) opens \(p["screen"] ?? ""), last event: \(p["last"] ?? "")")
            clearCards()
            shot("tour_" + id)
            for s in spots(probe(), "scrolls").prefix(3) where s.h > 0.15 {
                let name = String(s.n.split(separator: "@").first ?? "")
                let was = Double(s.n.split(separator: "@").last ?? "0") ?? 0
                let c0 = num(probe(), "clicks")
                at(s.x, s.y + s.h * 0.3).press(forDuration: 0.02, thenDragTo: at(s.x, max(0.05, s.y - s.h * 0.3)))
                sleep(1)
                let q = probe()
                let after = spots(q, "scrolls").first { $0.n.hasPrefix(name + "@") && abs($0.x - s.x) < 0.02 && abs($0.y - s.y) < 0.02 }
                let to = Double(after?.n.split(separator: "@").last ?? "0") ?? 0
                say((to > was + 5 ? "PASS" : "FAIL") + " scroll by finger on \(id) \(name): \(was) -> \(to), clicks during it \(num(q, "clicks") - c0)")
                if num(q, "clicks") > c0 || to <= was + 5 { shot("scroll_" + id) }
            }
        }
    }

    private func lifecycle() {
        XCUIDevice.shared.orientation = .landscapeRight
        sleep(3)
        say("info turned over: \(probe()["layout"] ?? ""), \(probe()["orientation"] ?? "")"); shot("turned_over")
        XCUIDevice.shared.orientation = .portrait
        sleep(3)
        say("info held upright: \(probe()["layout"] ?? ""), \(probe()["orientation"] ?? "")"); shot("held_upright")
        XCUIDevice.shared.orientation = .landscapeLeft
        sleep(2)
        XCUIDevice.shared.press(.home)
        sleep(4)
        shot("home_screen")
        app.activate()
        for i in 0..<30 {
            if app.state == .runningForeground { say("info in front again after \(i) s"); break }
            sleep(1)
        }
        shot("activated")
        let t0 = probe()["t"] as? Double ?? 0
        sleep(3)
        let t1 = probe()["t"] as? Double ?? 0
        say((t1 > t0 ? "PASS" : "FAIL") + " the game runs again after the home screen (\(t0) -> \(t1))")
        guard alive("going to the home screen and back") else { return }
        shot("back_from_home")
        clearCards()
        let before = num(probe(), "downs")
        if let r = spots(probe(), "named").first(where: { $0.n == "rail-Bench" }) { at(r.x, r.y).tap(); sleep(2) }
        let p = probe()
        say((num(p, "downs") > before && p["screen"] as? String == "Bench" ? "PASS" : "FAIL") + " touches work after coming back (screen \(p["screen"] ?? ""))")
        app.terminate(); sleep(1); app.launch(); sleep(10)
        say("info after a restart: screen \(probe()["screen"] ?? ""), modal \(probe()["modal"] ?? ""), week \(num(probe(), "week"))"); shot("restarted")
    }
}
