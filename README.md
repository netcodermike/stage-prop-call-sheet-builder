# Stage Prop Call Sheet Builder

Build act-by-act prop lists, track reset instructions, and flag props needed in conflicting places.

![Excerpt of the sample command output](docs/demo.webp)

## Run

Install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet build --nologo -c Release
dotnet bin/Release/net8.0/App.dll sample.json
```

## Prepare the call sheet

Give each physical prop a unique ID and a display name. For each scene,
enter an act number, name, start and end minutes relative to the start of
that act, and a list of prop calls. Each call supplies its prop ID, location,
and reset instruction. Use an empty call list for a scene with no props.

The program sorts scenes within each act and flags an overlap when the same
prop appears at different locations in the same act. A prop can appear
repeatedly at the same location. A scene can start exactly when another
ends without an overlap. Reset text appears beside its call in the report.

## Verify

After building, run `python check.py` with Python 3.11 or newer.
The checks cover the sample, edge cases, and invalid inputs.

## Report field `conflictingProps`

Sorted unique prop IDs needed in different locations at overlapping times.

Every JSON object must have unique field names, including nested records.
