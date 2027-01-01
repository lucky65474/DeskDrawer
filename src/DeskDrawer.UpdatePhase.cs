// v288-update: update state machine phases shared by UpdateService and the settings UI.
enum UpdatePhase
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Applying,
    Failed
}
