@echo off
setlocal
rem Removes the vrc_upload arm file (cancels a pending armed window).
set "ARMFILE=%LOCALAPPDATA%\UnityMCP\arm\vrc-upload.arm"
rem Honors UNITY_MCP_ARM_FILE when it is an absolute path (X:\... or \\server\...),
rem like the MCP server and the Unity plugin. No labels: this file has LF endings.
rem Never empty: cmd stops at :~1,1 of a variable that is not set.
set "UMCP_ARMV=-"
if defined UNITY_MCP_ARM_FILE set "UMCP_ARMV=%UNITY_MCP_ARM_FILE%"
if "%UMCP_ARMV:~1,1%"==":" set "ARMFILE=%UMCP_ARMV%"
if "%UMCP_ARMV:~0,2%"=="\\" set "ARMFILE=%UMCP_ARMV%"
rem Also clears a claim lock left behind by a crashed editor.
if exist "%ARMFILE%.lock" del "%ARMFILE%.lock"
if not exist "%ARMFILE%" (
    echo [UnityMCP] already disarmed (no arm file^).
    pause
    exit /b 0
)
del "%ARMFILE%"
rem Said with a loop variable: a bracket or an ampersand in the path would end the line.
if exist "%ARMFILE%" (
    for %%F in ("%ARMFILE%") do echo [UnityMCP] STILL ARMED - another program holds this file. Run this again: %%~F
    pause
    exit /b 1
)
for %%F in ("%ARMFILE%") do echo [UnityMCP] vrc_upload DISARMED: %%~F
pause
