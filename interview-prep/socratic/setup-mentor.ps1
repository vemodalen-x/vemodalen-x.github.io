param([string]$ModelPython = (Get-Command python.exe -ErrorAction Stop).Source)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:LOCALAPPDATA 'WenZhiTutor\runtime'
$python = (Resolve-Path -LiteralPath $ModelPython).Path
$uv = Join-Path $root 'tools\bin\uv.exe'
$dt = Join-Path $root 'dt\Scripts\python.exe'
# Do not install or replace anything in the user's ML environment.
& $python -I -B -c "import torch,accelerate; from transformers import AutoTokenizer; from huggingface_hub import snapshot_download; from pathlib import Path; p=Path(snapshot_download('Qwen/Qwen3-4B', local_files_only=True)); assert torch.cuda.is_available() and len(list(p.glob('model-*.safetensors'))) == 3; AutoTokenizer.from_pretrained(str(p),local_files_only=True)"
if ($LASTEXITCODE) { throw 'Check local Qwen/Qwen3-4B weights, CUDA, PyTorch, transformers and accelerate.' }
if (!(Test-Path -LiteralPath $uv)) {
    & $python -m pip install --disable-pip-version-check --target (Join-Path $root 'tools') 'uv==0.14.0' --index-url https://pypi.org/simple
    if ($LASTEXITCODE) { throw 'Could not install isolated uv.' }
}
if (!(Test-Path -LiteralPath $dt)) {
    & $uv venv --python 3.12 --no-project (Join-Path $root 'dt')
    if ($LASTEXITCODE) { throw 'Could not create private Python environment.' }
}
& $uv pip install --python $dt 'deeptutor[mastery]==1.7.7' --index-url https://pypi.org/simple
if ($LASTEXITCODE) { throw 'DeepTutor installation failed.' }
& $dt -I -B -c "from deeptutor.learning.semantic_assessment import judge_answers; from deeptutor.learning.scheduler import SpacedRepetitionScheduler"
if ($LASTEXITCODE) { throw 'DeepTutor Mastery import failed.' }
[IO.File]::WriteAllText((Join-Path $root 'model-python.txt'), $python, [Text.UTF8Encoding]::new($false))
Write-Output 'DeepTutor Mastery environment ready. Run the live check for end-to-end verification.'
