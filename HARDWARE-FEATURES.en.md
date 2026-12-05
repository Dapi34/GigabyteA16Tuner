# Hardware controls

The app has separate **Keyboard** and **Device** tabs.

Keyboard lighting uses Windows HID LampArray reports on compatible A16 keyboards. It supports color presets, custom color, brightness, rainbow mode, lights off, and returning control to the keyboard firmware. Settings are saved in the current user's registry.

The Device tab exposes firmware GPU mode and battery charge limit when the laptop reports valid WMI methods. It also offers optional MSI Afterburner profile selection for Quiet, Balanced, Auto, and Turbo. The app does not create or edit Afterburner profiles. Fn Lock, Windows-key lock, and touchpad switches are omitted because their behavior could not be verified on this laptop.

Third-party copyright and license notices are preserved in `THIRD-PARTY-MIT-LICENSE.txt`.
