"""Rasterize a Word-exported PDF using the packaged DOCX renderer's PNG pipeline.

Fallback for Windows environments without LibreOffice. Supply paths explicitly.
"""
import importlib.util, sys
from pathlib import Path
renderer_path, docx_path, pdf_path, output = sys.argv[1:]
spec=importlib.util.spec_from_file_location('packaged_docx_renderer',renderer_path)
module=importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)
if not Path(pdf_path).is_file(): raise FileNotFoundError(pdf_path)
module.convert_to_pdf=lambda *args,**kwargs: (str(Path(pdf_path).resolve()),'Native Word PDF export; LibreOffice is unavailable')
sys.argv=[renderer_path,docx_path,'--output_dir',output,'--dpi','120']
module.main()
