# Code signing policy

Current releases are unsigned. The Windows build workflow compiles the checked-out
source and uploads the distributable archive for the corresponding commit.

For a future SignPath Foundation application, document maintainers, reviewers
and signing approvers, require MFA, and configure signing to consume verified
CI output with manual approval. Review product metadata requirements before
enabling signing. CmdPause itself does not send telemetry. Launching the game
or opening community links can invoke separate applications or services.

See https://signpath.org/terms for the Foundation's eligibility requirements.
