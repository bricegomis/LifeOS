import Foundation
import UIKit
import Capacitor
import WidgetKit

@objc(LifeosNativeBridgePlugin)
public class LifeosNativeBridgePlugin: CAPPlugin, CAPBridgedPlugin {
    public let identifier = "LifeosNativeBridgePlugin"
    public let jsName = "LifeosNativeBridge"
    public let pluginMethods: [CAPPluginMethod] = [
        CAPPluginMethod(name: "saveWidgetSnapshot", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "clearWidgetSnapshot", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "reloadWidgetTimelines", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "setKeepAwake", returnType: CAPPluginReturnPromise)
    ]
    
    // MARK: - Snapshot
    @objc func saveWidgetSnapshot(_ call: CAPPluginCall) {
        guard let snapshotObj = call.getObject("snapshot") else {
            call.reject("Missing snapshot object")
            return
        }
        
        do {
            let data = try JSONSerialization.data(withJSONObject: snapshotObj, options: [.prettyPrinted])
            try SharedAppGroup.saveWidgetSnapshot(data: data)
            WidgetCenter.shared.reloadAllTimelines()
            call.resolve()
        } catch {
            call.reject("Failed to save snapshot: \(error.localizedDescription)")
        }
    }
    
    @objc func clearWidgetSnapshot(_ call: CAPPluginCall) {
        do {
            try SharedAppGroup.clearWidgetSnapshot()
            WidgetCenter.shared.reloadAllTimelines()
            call.resolve()
        } catch {
            call.reject("Failed to clear snapshot: \(error.localizedDescription)")
        }
    }
    
    // MARK: - Widgets
    @objc func reloadWidgetTimelines(_ call: CAPPluginCall) {
        WidgetCenter.shared.reloadAllTimelines()
        call.resolve()
    }

    // MARK: - Screen
    /// Keeps the screen on (guided run of a sport routine) or lets it sleep again.
    @objc func setKeepAwake(_ call: CAPPluginCall) {
        let enabled = call.getBool("enabled") ?? false
        DispatchQueue.main.async {
            UIApplication.shared.isIdleTimerDisabled = enabled
            call.resolve()
        }
    }
}
